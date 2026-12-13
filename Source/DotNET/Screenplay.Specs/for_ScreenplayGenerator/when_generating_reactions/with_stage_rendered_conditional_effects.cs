// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions;

public class with_stage_rendered_conditional_effects : a_generated_document
{
    const string Condition = "if ((@event.Amount > 10))";
    const string Production = "effects.Add(new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(context.EventSourceId, new global::Library.Authors.Welcoming.Followed(@event.Amount)));";
    const string Command = "new global::Library.Authors.Welcoming.SendWelcome(@event.Amount)";
    const string AcknowledgedCommand = "global::Cratis.Arc.Chronicle.Reactors.Invoke.Command(" + Command + ").Acknowledge(global::Cratis.Arc.Chronicle.Reactors.Refused.ByValidation)";
    const string Reactor = $$"""
        namespace Library.Authors.Welcoming;
        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record Started(int Amount);
        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record Followed(int Amount);
        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record WelcomeSent(int Amount);
        [global::Cratis.Arc.Commands.ModelBound.CommandAttribute]
        public record SendWelcome(int Amount)
        {
            public WelcomeSent Handle() => new(Amount);
        }
        [global::Cratis.Chronicle.Reactors.ReactorAttribute("Worker")]
        [global::Cratis.Chronicle.Reactors.OnceOnlyAttribute]
        public class Worker : global::Cratis.Chronicle.Reactors.IReactor
        {
            public global::System.Collections.Generic.IEnumerable<object> Started(global::Library.Authors.Welcoming.Started @event, global::Cratis.Chronicle.Events.EventContext context)
            {
                var effects = new global::System.Collections.Generic.List<object>();
                {{Condition}}
                {
                    {{Production}}
                    effects.Add({{Command}});
                }
                return effects;
            }
        }
        """;

    SemanticSlice Slice => Bound.Value.Model.Application.Modules.Single().Features.Single().Slices.Single();

    SemanticReactionTrigger Trigger => Slice.Reactions.Single().Triggers.Single();

    [Theory]
    [InlineData(Command, 0)]
    [InlineData(AcknowledgedCommand, 1)]
    public void should_recover_the_stage_condition_and_effects_without_a_requirement(string command, int refusalBranches)
    {
        GenerateReactor(Reactor.Replace(Command, command, StringComparison.Ordinal));

        AssertDocument();
        Trigger.RequirementId.ShouldBeNull();
        var amount = Slice.Events.Single(@event => @event.Id == Trigger.Source).Properties.Single();
        Trigger.Where.ShouldEqual(new SemanticComparison(new(amount.Id, null), SemanticComparisonOperator.GreaterThan, new(default, new SemanticNumberValue(10))));
        Trigger.Produces.Single().EventContract.ShouldEqual(Slice.Events.Single(@event => @event.Name == "Followed").Id);
        var invocation = Trigger.Invokes.Single();
        invocation.Command.ShouldEqual(Slice.Commands.Single(command => command.Name == "SendWelcome").Id);
        invocation.OnRefused.Length.ShouldEqual(refusalBranches);
    }

    [Theory]
    [InlineData("return effects;", "else { effects.Clear(); } return effects;")]
    [InlineData("return effects;", "if (@event.Amount < 0) { " + Production + " } return effects;")]
    [InlineData(Condition, "if (global::System.Math.Abs(@event.Amount) > 10)")]
    [InlineData(Condition, Condition + " " + Production)]
    [InlineData("return effects;", "effects.Clear(); return effects;")]
    [InlineData(Production, "effects.Clear(); " + Production)]
    [InlineData("var effects = new global::System.Collections.Generic.List<object>();", "global::System.Collections.Generic.List<object> effects = [];")]
    public void should_keep_file_backing_for_a_different_handler_shape(string original, string replacement)
    {
        GenerateReactor(Reactor.Replace(original, replacement, StringComparison.Ordinal));

        AssertDocument();
        Trigger.RequirementId.ShouldNotBeNull();
        Trigger.Produces.ShouldBeEmpty();
        Trigger.Invokes.ShouldBeEmpty();
    }

    void GenerateReactor(string source) => Generate(("Library/Authors/Welcoming/Worker.cs", source));
}
