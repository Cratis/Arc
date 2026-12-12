// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_capture_binding_another_type : a_generated_document
{
    const string LookalikeAppend = """
        namespace Library.Sales.Orders.ReceiveOrders;

        public record EventForEventSourceId(Library.Sales.Orders.OrderId EventSourceId, object Event)
        {
            public string? IdempotencyKey { get; init; }
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_keep_the_reaction_when_a_short_name_binds_to_a_type_the_template_does_not_name(bool keyIsEventSource)
    {
        Generate(stage_shortened_capture_source.Files(keyIsEventSource, ("Library/Sales/Orders/ReceiveOrders/EventForEventSourceId.cs", LookalikeAppend)));

        Result.Source.ShouldNotContain("capture OrderIntake");
        Result.Source.ShouldContain("reaction");
        Result.Source.ShouldContain("file Sales/Orders/ReceiveOrders/OrderIntake.cs");
        AssertDocument();
    }
}
