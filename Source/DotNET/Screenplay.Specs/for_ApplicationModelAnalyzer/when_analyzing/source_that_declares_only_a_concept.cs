// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;

namespace Cratis.Arc.Screenplay.for_ApplicationModelAnalyzer.when_analyzing;

/// <summary>
/// A project that declares only a concept still emits that concept, so the document does describe something.
/// </summary>
public class source_that_declares_only_a_concept : Specification
{
    const string Source = """
        using Cratis.Concepts;

        namespace Library.Catalog;

        public record BookTitle(string Value) : ConceptAs<string>(Value);
        """;

    ApplicationModelAnalysis _analysis;

    void Establish() => _analysis = Analyzed.Source(Source);

    [Fact] void should_emit_the_concept() => _analysis.Model.Concepts.Select(_ => _.Name).ShouldContain("BookTitle");
    [Fact] void should_not_report_that_it_declares_nothing() => _analysis.Diagnostics.Any(_ => _.Code == ScreenplayDiagnosticCodes.AnalysisUnavailable).ShouldBeFalse();
}
