// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_running;

public class a_refused_document : Specification
{
    const string EventWithUnstatableRemarks = """
        using Cratis.Chronicle.Events;

        namespace Library.Catalog.Browsing;

        /// <remarks>
        /// ```
        /// </remarks>
        [EventType]
        public record InterestNoted(string InterestId);
        """;

    ScreenplayGenerationRun _run;

    void Because() => _run = new ScreenplayGenerator().Run(
        [Analyzed.Compile([.. AnonymousPolicySources.ReservedAuthentication("Authenticated"), ("Library/Catalog/Browsing/Noted.cs", EventWithUnstatableRemarks)])],
        new());

    [Fact] void should_refuse_the_document() => _run.IsRefused.ShouldBeTrue();
    [Fact] void should_hand_out_no_text() => _run.Source.ShouldBeEmpty();
    [Fact] void should_keep_the_diagnostics_that_are_not_refusals() => _run.Diagnostics.Select(_ => _.Code).ShouldContain(ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart);
}
