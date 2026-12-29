// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads.from_a_command_that_only_refuses;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads;

public class from_a_requirement_on_the_command_that_appends_nothing : a_protected_document
{
    const string Command = """
        [Command, ReadProtection(ReadProtectionMode.On)]
        public record RequireApproval(string Id, string SourceId, bool Approved)
        {
            static bool Check(bool approved) => approved;
            static string Message() => "Approval required.";

            public Decision Handle([LookUpBy(nameof(SourceId))] Current? current)
            {
                if (current is null) return Decision.FromT1(ValidationResult.Error("Current does not exist."));
                if (!(object.Equals(Approved, true))) return Decision.FromT1(ValidationResult.Error("Approval required."));
                return Decision.FromT0([]);
            }
        }
        """;

    [Fact]
    void should_state_approval_as_a_requirement_without_a_handler()
    {
        Generate(Library(Command, Current, EmptyDecision));

        Result.Source.ShouldContain("reads Current by sourceId");
        Result.Source.ShouldContain("require approved == true");
        Result.Source.ShouldContain("message \"Approval required.\"");
        Result.Source.ShouldNotContain("handler");
        Result.Source.ShouldNotContain("produces");
        AssertBindsAtV25(Result);
    }

    [Theory]
    [InlineData("object.Equals(Approved, true)", "Check(Approved)")]
    [InlineData("Error(\"Approval required.\")", "Error(Message())")]
    public void should_keep_the_handler_for_an_unreadable_guard(string original, string replacement)
    {
        Generate(Library(Command.Replace(original, replacement, StringComparison.Ordinal), Current, EmptyDecision));

        Result.Source.ShouldContain("handler");
        Result.Source.ShouldNotContain("require approved");
    }
}
