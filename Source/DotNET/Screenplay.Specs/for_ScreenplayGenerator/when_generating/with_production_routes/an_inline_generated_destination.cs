// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_production_routes;

public class an_inline_generated_destination : a_generated_document
{
    const string Usings = """
        global using Cratis.Arc.Commands;

        """;

    const string Command = """
        [EventType] public record Created(string Note);

        [Command] public record Create()
        {
            public global::Cratis.Chronicle.EventSequences.EventsWithConcurrencyScopes Handle(
                [GeneratedValue("id", Freshness = GeneratedValueFreshness.Unguarded)] AuthorId id)
            {
                return new global::Cratis.Chronicle.EventSequences.EventsWithConcurrencyScopes(
                    [new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(id, new Created("new"))],
                    global::System.Linq.Enumerable.Select(
                        global::System.Linq.Enumerable.Distinct<global::Cratis.Chronicle.Events.EventSourceId>([id]),
                        source => new global::System.Collections.Generic.KeyValuePair<global::Cratis.Chronicle.Events.EventSourceId, global::Cratis.Chronicle.EventSequences.Concurrency.ConcurrencyScope>(
                            source, new(global::Cratis.Chronicle.Events.EventSequenceNumber.BeforeFirst, EventSourceId: source))));
            }
        }
        """;

    [Fact]
    void should_state_the_event_for_the_generated_identity()
    {
        Generate(new ScreenplayOptions(), (Analyzed.SlicePath, Usings + GeneratedValueSources.With(Command)));

        Result.Source.ShouldContain("id AuthorId generated identifier");
        Result.Source.ShouldContain("produces event Created");
        Result.Source.ShouldContain("for id");
        Result.Source.ShouldContain("note String = \"new\"");
        Result.Source.ShouldNotContain("handler");
        Result.Diagnostics.ShouldBeEmpty();
        AssertDocument();
    }

    [Theory]
    [InlineData("[id]", "[AuthorId.New()]")]
    [InlineData("global::Cratis.Chronicle.Events.EventSequenceNumber.BeforeFirst", "new global::Cratis.Chronicle.Events.EventSequenceNumber(1)")]
    void should_keep_the_handler_when_the_scope_does_not_match(string original, string replacement)
    {
        var command = Command.Replace(original, replacement, StringComparison.Ordinal);
        Generate(new ScreenplayOptions(), (Analyzed.SlicePath, Usings + GeneratedValueSources.With(command)));

        Result.Source.ShouldContain("handler");
        Result.Source.ShouldNotContain("generated identifier");
        Result.Source.ShouldNotContain("produces");
        AssertPartialDocument();
    }
}
