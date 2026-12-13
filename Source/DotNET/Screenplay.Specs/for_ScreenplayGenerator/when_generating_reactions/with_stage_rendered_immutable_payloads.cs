// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions;

public class with_stage_rendered_immutable_payloads : a_generated_document
{
    const string Reactor = """
        namespace Library.Authors.Welcoming;
        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record Started(global::System.Collections.Generic.IReadOnlyList<string> Names);
        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record Followed(global::System.Collections.Immutable.ImmutableArray<string> Authors);
        [global::Cratis.Chronicle.Reactors.ReactorAttribute("Worker")]
        [global::Cratis.Chronicle.Reactors.OnceOnlyAttribute]
        public class Worker : global::Cratis.Chronicle.Reactors.IReactor
        {
            public global::System.Collections.Generic.IEnumerable<object> Started(global::Library.Authors.Welcoming.Started @event, global::Cratis.Chronicle.Events.EventContext context)
            {
                var effects = new global::System.Collections.Generic.List<object>();
                effects.Add(new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(context.EventSourceId, new global::Library.Authors.Welcoming.Followed(global::System.Collections.Immutable.ImmutableArray.ToImmutableArray(@event.Names))));
                return effects;
            }
        }
        """;

    SemanticSlice Slice => Bound.Value.Model.Application.Modules.Single().Features.Single().Slices.Single();

    SemanticReactionTrigger Trigger => Slice.Reactions.Single().Triggers.Single();

    [Fact]
    public void should_recover_the_stage_collection_mapping_without_a_requirement()
    {
        GenerateReactor(Reactor);

        AssertDocument();
        Trigger.RequirementId.ShouldBeNull();
        var production = Trigger.Produces.Single();
        var source = Slice.Events.Single(@event => @event.Id == Trigger.Source);
        var target = Slice.Events.Single(@event => @event.Name == "Followed");
        production.EventContract.ShouldEqual(target.Id);
        var mapping = production.Mappings.Single();
        mapping.TargetProperty.ShouldEqual(target.Properties.Single().Id);
        var value = Assert.IsType<SemanticResolvedExpression>(mapping.Source);
        value.Root.ShouldEqual(SemanticExpressionRootKind.Event);
        value.Target.ShouldEqual(source.Properties.Single().Id);
    }

    [Theory]
    [InlineData("global::System.Linq.Enumerable.Reverse(@event.Names)")]
    [InlineData("global::System.Collections.Immutable.ImmutableArray.ToImmutableArray(@event.Names)")]
    public void should_keep_file_backing_when_the_source_does_not_map_on_its_own(string source)
    {
        GenerateReactor(Reactor.Replace("@event.Names", source, StringComparison.Ordinal));

        AssertDocument();
        Trigger.RequirementId.ShouldNotBeNull();
        Trigger.Produces.ShouldBeEmpty();
    }

    void GenerateReactor(string source) => Generate(("Library/Authors/Welcoming/Worker.cs", source));
}
