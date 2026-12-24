// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class when_verification_rejects_the_document : a_generated_document
{
    const string Fixture = "InventedPrivateCase";

    const string First = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;

        namespace Library.Projects.First;

        public enum Code { Ordinary }
        [EventType] public record FirstRegistered(Code Value);
        [Command] public record RegisterFirst(Code Value)
        {
            public FirstRegistered Handle() => new(Value);
        }
        """;

    (string Path, string Text)[] _sources;

    void Establish() => _sources =
        [("Library/Projects/First/First.cs", First), .. Command("Code", $"Code.{Fixture}", Pii, declarations: $"public enum Code {{ {Fixture} }}")];

    void Because() => Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.Keep }, _sources);

    [Fact] void should_keep_the_marked_fixture_in_the_document() => Result.Source.ShouldContain(Fixture, StringComparison.OrdinalIgnoreCase);
    [Fact] void should_report_a_verification_failure() => Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotCompile && diagnostic.Severity == ScreenplayDiagnosticSeverity.Error);
    [Fact] void should_not_repeat_the_fixture_in_diagnostics() => Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.ToString().Contains(Fixture, StringComparison.OrdinalIgnoreCase));
}
