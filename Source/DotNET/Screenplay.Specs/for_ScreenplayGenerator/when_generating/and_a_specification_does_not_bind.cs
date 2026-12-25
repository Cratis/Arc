// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class and_a_specification_does_not_bind : a_printed_document
{
    const string Fixture = "Invented/ScenarioZone";
    const string Source = $$"""
        domain Library
        module Library
          feature Authors
            slice StateChange Registration
              event Done
              specification WithAClock
                given time zone "{{Fixture}}"
                given clock "2025-03-02T10:00:00Z"
                when clock "2025-03-03T10:00:00Z"
                then Done
        """;

    void Because() => Generate(Source);

    [Fact] void should_keep_the_document_available_to_inspect() => Result.Source.ShouldEqual(Source);
    [Fact] void should_identify_the_binder_error_and_position() => Result.Diagnostics.ShouldContain(diagnostic =>
        diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind && diagnostic.Severity == ScreenplayDiagnosticSeverity.Error &&
        diagnostic.Message.Contains("PLAY0852", StringComparison.Ordinal) && diagnostic.Message.Contains("line 7, column 9", StringComparison.Ordinal));
    [Fact] void should_not_repeat_the_fixture() => Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.ToString().Contains(Fixture, StringComparison.Ordinal));
}
