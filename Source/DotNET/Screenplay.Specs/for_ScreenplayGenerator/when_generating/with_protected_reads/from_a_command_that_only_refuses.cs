// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads;

public class from_a_command_that_only_refuses : a_protected_document
{
    internal const string Current = """
        [EventType] public record Stored(string Value);
        [EventType] public record Discarded();
        [ReadModel]
        public record Current(string Id, string Value)
        {
            public static Current? ById(IReadModels readModels, EventSourceId id) => null;
        }
        public class CurrentProjection : IProjectionFor<Current>
        {
            public void Define(IProjectionBuilderFor<Current> builder) => builder
                .From<Stored>(from => from.Set(current => current.Value).To(e => e.Value))
                .RemovedWith<Discarded>();
        }
        """;

    internal const string EmptyDecision = """
        using Decision = global::OneOf.OneOf<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.EventSequences.EventForEventSourceId>, global::Cratis.Arc.Validation.ValidationResult>;
        """;

    const string Command = """
        [global::Cratis.Arc.Commands.ReadProtectionAttribute(global::Cratis.Arc.Commands.ReadProtectionMode.On)]
        [Command]
        public record NoFacts(string Id, string SourceId)
        {
            public Decision Handle([global::Cratis.Arc.Commands.LookUpByAttribute(nameof(NoFacts.SourceId))] Current? current)
            {
                if (current is null) return Decision.FromT1(global::Cratis.Arc.Validation.ValidationResult.Error("Current does not exist."));
                if (!(!global::System.Object.Equals(current.Value, ""))) return Decision.FromT1(global::Cratis.Arc.Validation.ValidationResult.Error("Value is empty."));
                return Decision.FromT0([]);
            }
        }
        """;

    [Fact]
    void should_state_the_read_and_requirement_without_a_handler()
    {
        Generate(Library(Command, Current, EmptyDecision));

        Result.Source.ShouldContain("reads Current by sourceId");
        Result.Source.ShouldContain("require Current.value != \"\"");
        Result.Source.ShouldNotContain("produces");
        Result.Source.ShouldNotContain("handler");
        AssertBindsAtV25(Result);
        Capped.Source.ShouldContain("handler");
        Capped.Source.ShouldNotContain("reads Current");
        Capped.Source.ShouldNotContain("require Current.value");
    }

    [Theory]
    [InlineData("global::System.Console.WriteLine(current.Value); return Decision.FromT0([]);")]
    [InlineData("return Decision.FromT0([default!]);")]
    [InlineData("var events = global::System.Array.Empty<global::Cratis.Chronicle.EventSequences.EventForEventSourceId>(); return Decision.FromT0(events);")]
    public void should_keep_a_handler_when_other_behavior_is_not_proven(string ending)
    {
        Generate(Library(Command.Replace("return Decision.FromT0([]);", ending, StringComparison.Ordinal), Current, EmptyDecision));

        Result.Source.ShouldContain("handler");
        Result.Source.ShouldNotContain("produces");
    }

    [Fact]
    void should_restore_the_handler_when_the_compiler_refuses_the_read()
    {
        Generate(Library(Command, Current.Replace(".RemovedWith<Discarded>()", "", StringComparison.Ordinal), EmptyDecision));

        Result.Source.ShouldContain("handler");
        Result.Source.ShouldNotContain("reads Current");
        Result.Source.ShouldNotContain("require Current.value");
        Codes(Result).Contains(ScreenplayDiagnosticCodes.UnprotectableCommandRead).ShouldBeTrue();
    }
}
