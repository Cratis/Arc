// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_declaring_read_models.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

/// <summary>
/// Text a command gives an event is a value, so the document has to carry it as the source states it and still compile.
/// </summary>
public class a_command_giving_an_event_exact_text : a_read_model_document
{
    [Theory]
    [InlineData("\" padded \"")]
    [InlineData("\"two  spaces\"")]
    [InlineData("\"   \"")]
    [InlineData("\"He said \\\"hi\\\"\"")]
    [InlineData("\"first\\nsecond\"")]
    void should_state_the_text_unchanged(string literal)
    {
        GenerateSlice($$"""
            using System;
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;

            namespace Library.Orders.Placing;

            public record OrderId(Guid Value) : EventSourceId<Guid>(Value);

            [EventType]
            public record OrderPlaced(string Note);

            [Command]
            public record PlaceOrder(OrderId OrderId)
            {
                public OrderPlaced Handle() => new({{literal}});
            }
            """);

        Says($"note String = {literal}").ShouldBeTrue();
        CompilationFindings.ShouldBeEmpty();
    }
}
