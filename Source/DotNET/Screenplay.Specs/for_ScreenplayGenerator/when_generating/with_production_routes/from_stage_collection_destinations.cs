// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_production_routes;

public class from_stage_collection_destinations : a_generated_document
{
    const string Split = """
        using System.Collections.Generic;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.EventSequences;

        namespace Library.Feature.Orders;

        [Command]
        public record PlaceOrder(string OrderId, string ProductId, long Quantity) : ICanProvideEventSourceId
        {
            public EventSourceId GetEventSourceId() => OrderId;
            public IEnumerable<EventForEventSourceId> Handle() => [new EventForEventSourceId(OrderId, new OrderPlaced(OrderId)), new EventForEventSourceId(ProductId, new StockReserved(Quantity))];
        }

        [EventType]
        public record OrderPlaced(string OrderId);

        [EventType]
        public record StockReserved(long Quantity);
        """;

    const string Uniform = """
        using System;
        using System.Collections.Generic;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.EventSequences;

        namespace Library.Feature.Records;

        public record RecordId(Guid Value) : EventSourceId<Guid>(Value);

        [Command]
        public record Record(RecordId Id, string Value) : ICanProvideEventSourceId
        {
            public EventSourceId GetEventSourceId() => Id;
            public IEnumerable<EventForEventSourceId> Handle() => [new EventForEventSourceId(Id, new Renamed(Value)), new EventForEventSourceId(Id, new Recorded(Value))];
        }

        [EventType("Original")]
        public record Renamed(string Value);

        [EventType]
        public record Recorded(string Value);
        """;

    [Theory]
    [InlineData(Split, "orderId", "productId")]
    [InlineData(Uniform, "id", "id")]
    public void should_keep_the_command_default_and_each_individual_destination(string source, string defaultProperty, string secondProperty)
    {
        Generate((Analyzed.SlicePath, source));
        AssertPartialDocument();
        var command = Command();
        var identifier = command.Properties.Single(property => property.IsIdentifier);
        identifier.Name.ShouldEqual(defaultProperty);
        command.Destination!.Type.ShouldEqual(identifier.Type);
        Target(command.Destination.Value).ShouldEqual(identifier.Id);
        var secondDestination = command.Properties.Single(property => property.Name == secondProperty);
        command.Produces.Select(production => Target(production.Destination)).ShouldEqual([identifier.Id, secondDestination.Id]);
        command.Produces.All(production => production.Route is null).ShouldBeTrue();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnrepresentableProductionDestination).ShouldBeFalse();
    }

    [Theory]
    [InlineData("ProductId, new StockReserved", "ProductId.Trim(), new StockReserved")]
    [InlineData("new EventForEventSourceId(ProductId, new StockReserved(Quantity))", ".. new EventForEventSourceId[] { new EventForEventSourceId(ProductId, new StockReserved(Quantity)) }")]
    [InlineData("IEnumerable<EventForEventSourceId> Handle()", "EventForEventSourceId[] Handle()")]
    [InlineData("OrderId, new OrderPlaced", "ProductId, new OrderPlaced")]
    public void should_withhold_all_destinations_when_the_entire_collection_cannot_be_proven(string original, string replacement)
    {
        Generate((Analyzed.SlicePath, Split.Replace(original, replacement, StringComparison.Ordinal)));
        AssertPartialDocument();
        var command = Command();
        command.Destination.ShouldBeNull();
        command.Properties.Any(property => property.IsIdentifier).ShouldBeFalse();
        command.Produces.Length.ShouldEqual(2);
        command.Produces.All(production => production.Destination is null).ShouldBeTrue();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnrepresentableProductionDestination).ShouldBeTrue();
    }

    static SemanticId Target(SemanticExpression? expression) => Assert.IsType<SemanticResolvedExpression>(expression).Target;

    SemanticCommand Command() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Single();
}
