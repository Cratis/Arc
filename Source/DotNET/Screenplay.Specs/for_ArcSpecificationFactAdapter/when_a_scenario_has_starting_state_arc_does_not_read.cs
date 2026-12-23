// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Cratis.Screenplay.Printing;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_has_starting_state_arc_does_not_read : Specification
{
    (string Name, string? Call, Analysis Analysis)[] _unread;
    (string Name, Analysis Baseline, Analysis Changed, string BaselineDocument, string ChangedDocument)[] _harmless;

    void Because()
    {
        _unread = StartingStateScenarios.ReadModelCases.Concat(StartingStateScenarios.CommandCases).Concat(StartingStateScenarios.IndirectCases)
            .Append((Scenario: "event with command target", Addition: "AppendOnce", Call: (string?)"AppendOnce"))
            .Select(input => ($"{input.Scenario}: {input.Addition}", input.Call, Analyze(input.Scenario, input.Addition)))
            .ToArray();
        _harmless = StartingStateScenarios.HarmlessCases.Select(input =>
        {
            var baseline = Analyze(input.Scenario);
            var changed = Analyze(input.Scenario, input.Addition);
            return (input.Addition, baseline, changed, Lower(baseline.Contribution), Lower(changed.Contribution));
        }).ToArray();
    }

    [Fact]
    void should_bind_each_fixture() => _unread.SelectMany(_ => _.Analysis.Errors)
        .Concat(_harmless.SelectMany(_ => _.Baseline.Errors.Concat(_.Changed.Errors))).ShouldBeEmpty();

    [Fact]
    void should_omit_the_facts_for_unread_scenarios() => _unread
        .Where(_ => _.Analysis.Contribution.Facts.Count > 0).Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_report_one_unreadable_scenario_diagnostic_for_each_unread_scenario() => _unread
        .Where(_ => !_.Analysis.Contribution.Diagnostics.Select(diagnostic => diagnostic.Code).SequenceEqual(["ARCSP0001"]))
        .Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_name_the_unread_call() => _unread
        .Where(_ => _.Call is { } call && !_.Analysis.Contribution.Diagnostics.Any(diagnostic => diagnostic.Message.Contains($"'{call}'", StringComparison.Ordinal)))
        .Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_not_disclose_any_fixture_value() => _unread
        .Where(_ => _.Analysis.Contribution.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(StartingStateScenarios.FixtureValue, StringComparison.Ordinal)))
        .Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_keep_the_scenario_facts_with_harmless_calls() => _harmless
        .Where(_ => _.Baseline.Contribution.Facts.OfType<SpecificationScenarioFact>().Count() != 1 ||
            !_.Changed.Contribution.Facts.Select(fact => fact.Id.Value).SequenceEqual(_.Baseline.Contribution.Facts.Select(fact => fact.Id.Value)))
        .Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_lower_the_same_document_with_harmless_calls() => _harmless
        .Where(_ => _.ChangedDocument != _.BaselineDocument).Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_not_warn_about_harmless_calls() => _harmless
        .Where(_ => _.Changed.Contribution.Diagnostics.Count > 0).Select(_ => _.Name).ShouldBeEmpty();

    static Analysis Analyze(string scenario, string addition = "")
    {
        var compilation = Analyzed.Project("Projects", [], StartingStateScenarios.With(scenario, addition));
        var project = SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation);
        var contribution = new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([project]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
        return new(Analyzed.ErrorsIn(compilation).ToArray(), contribution);
    }

    static string Lower(AdapterContribution contribution)
    {
        var graph = new GenerationResolver().Resolve([contribution]);
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        return new ScreenplayPrinter().Print(lowering.Application);
    }

    sealed record Analysis(string[] Errors, AdapterContribution Contribution);
}
