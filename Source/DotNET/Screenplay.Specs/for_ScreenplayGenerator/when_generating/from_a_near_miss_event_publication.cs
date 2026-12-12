// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_near_miss_event_publication : a_generated_document
{
    [Fact]
    public void should_keep_a_reactor_that_is_not_exactly_the_publication_template()
    {
        foreach (var (before, after) in _mutations)
        {
            Generate(stage_publication_source.Files(source =>
            {
                source.ShouldContain(before);
                return source.Replace(before, after, StringComparison.Ordinal);
            }));

            Result.Source.ShouldNotContain("direction outbound");
            Result.Source.ShouldContain("reaction");
            Result.Source.ShouldContain("OrderShippedPublisher.cs");
            AssertDocument();
        }
    }

    [Theory]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("new global::Library.Shipping.OrderStatus(\"pa\\\"cked\")")]
    [InlineData("new global::Library.Shipping.OrderStatus(@event.Carrier)")]
    [InlineData("\"packed\"")]
    public void should_keep_a_reactor_whose_argument_has_a_form_stage_does_not_render_here(string status)
    {
        Generate(stage_publication_source.Files(status: status));

        Result.Source.ShouldNotContain("direction outbound");
    }

    static readonly (string Before, string After)[] _mutations =
    [
        ("if (previous is null || !SamePublicValue(previous, published))", "if (previous is null || SamePublicValue(previous, published))"),
        ("EventSequenceId.Outbox", "EventSequenceId.Log"),
        ("throw new PublicationAppendFailed();", "return;"),
        ("outbox.Append(context.EventSourceId, published)", "outbox.Append(context.EventSourceId, published, tags: [\"x\"])"),
        ("var published", "global::System.GC.KeepAlive(@event); var published"),
        ("public async global::System.Threading.Tasks.Task OnOrderPacked", "public void Extra() { }\n\n    public async global::System.Threading.Tasks.Task OnOrderPacked")
    ];
}
