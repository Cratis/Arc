// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads.from_a_command_that_only_refuses;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads;

public class from_two_reads_that_append_nothing : a_protected_document
{
    const string Other = """
        [EventType] public record OtherStored(string Value);
        [EventType] public record OtherDiscarded();
        [ReadModel]
        public record Other(string Id, string Value)
        {
            public static Other? ById(IReadModels readModels, EventSourceId id) => null;
        }
        public class OtherProjection : IProjectionFor<Other>
        {
            public void Define(IProjectionBuilderFor<Other> builder) => builder
                .From<OtherStored>(from => from.Set(other => other.Value).To(e => e.Value))
                .RemovedWith<OtherDiscarded>();
        }
        """;

    const string MergeCommand = """
        [Command, ReadProtection(ReadProtectionMode.On)]
        public record Merge(string Id, string Lookup)
        {
            public Decision Handle([LookUpBy(nameof(Lookup))] Current? first, [LookUpBy(nameof(Lookup))] Other? second)
            {
                if (first is null) return Decision.FromT1(ValidationResult.Error("Current does not exist."));
                if (second is null) return Decision.FromT1(ValidationResult.Error("Other does not exist."));
                return Decision.FromT0([]);
            }
        }
        """;

    void Because() => Generate(Library(MergeCommand, Current + Other, EmptyDecision));

    [Fact]
    void should_state_both_reads_without_a_handler()
    {
        Result.Source.ShouldContain("reads Current as first by lookup");
        Result.Source.ShouldContain("reads Other as second by lookup");
        Result.Source.ShouldNotContain("handler");
        Result.Source.ShouldNotContain("produces");
        AssertBindsAtV25(Result);
    }
}
