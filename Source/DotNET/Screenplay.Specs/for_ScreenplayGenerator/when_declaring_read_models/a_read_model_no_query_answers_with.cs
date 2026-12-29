// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_declaring_read_models.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_declaring_read_models;

/// <summary>
/// A read model nothing looks up. Its event source identity is what identifies an instance, and it cannot carry <c>[Key]</c>.
/// </summary>
public class a_read_model_no_query_answers_with : a_read_model_document
{
    [Theory]
    [InlineData("OrderId OrderId")]
    [InlineData("OrderId Id")]
    [InlineData("string Status, OrderId OrderId")]
    void should_state_the_event_source_identity_as_key(string properties)
    {
        GenerateReadModel(properties);

        KeyedLines.Count().ShouldEqual(1);
        KeyedLines.Single().ShouldContain("OrderId key");
        AssertDocument();
    }

    [Theory]
    [InlineData("string Status, CustomerId CustomerId")]
    [InlineData("OrderId OrderId, CustomerId CustomerId")]
    [InlineData("Guid Id, OrderId OrderId")]
    [InlineData("string Status, OrderId? OrderId")]
    void should_not_guess_a_key_the_source_does_not_settle(string properties)
    {
        GenerateReadModel(properties);

        KeyedLines.ShouldBeEmpty();
    }

    [Fact]
    void should_keep_the_key_the_source_states()
    {
        GenerateReadModel("[Key] string Number, OrderId OrderId");

        KeyedLines.Single().ShouldEqual("number String key");
    }

    [Fact]
    void should_leave_the_identity_to_a_query_when_there_is_one()
    {
        GenerateReadModel("OrderId OrderId", "public static OrderStateEntry? ById(OrderId orderId) => null;");

        KeyedLines.ShouldBeEmpty();
        AssertDocument();
    }

    IEnumerable<string> KeyedLines => Result.Source.Split('\n').Select(_ => _.Trim()).Where(_ => _.EndsWith(" key", StringComparison.Ordinal));

    void GenerateReadModel(string properties, string members = "") => GenerateSlice($$"""
        #nullable enable
        using System;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;
        using Cratis.Chronicle.Projections.ModelBound;

        namespace Library.Orders.Status;

        public record OrderId(Guid Value) : EventSourceId<Guid>(Value);

        public record CustomerId(Guid Value) : EventSourceId<Guid>(Value);

        [EventType]
        public record OrderPlaced(string Status);

        [ReadModel]
        [FromEvent<OrderPlaced>]
        public record OrderStateEntry({{properties}})
        {
            {{members}}
        }
        """);
}
