// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Cratis.Screenplay.Printing;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_has_starting_state_arc_does_not_read
{
    public static TheoryData<string, string, string> ReadModelCases => StartingStateScenarios.ReadModelCases;
    public static TheoryData<string, string, string> CommandCases => StartingStateScenarios.CommandCases;
    public static TheoryData<string, string, string> IndirectCases => StartingStateScenarios.IndirectCases;
    public static TheoryData<string, string> HarmlessCases => StartingStateScenarios.HarmlessCases;

    [Theory]
    [MemberData(nameof(ReadModelCases))]
    [MemberData(nameof(CommandCases))]
    [MemberData(nameof(IndirectCases))]
    public void should_replace_the_scenario_facts_with_one_diagnostic(string scenario, string addition, string call)
    {
        var contribution = Analyze(scenario, addition);

        contribution.Facts.ShouldBeEmpty();
        var diagnostic = Assert.Single(contribution.Diagnostics);
        diagnostic.Code.ShouldEqual("ARCSP0001");
        diagnostic.Message.ShouldContain($"'{call}'");
        diagnostic.Message.ShouldNotContain(StartingStateScenarios.FixtureValue);
    }

    [Theory]
    [MemberData(nameof(HarmlessCases))]
    public void should_contribute_the_same_scenario_with_harmless_calls(string scenario, string addition)
    {
        var baseline = Analyze(scenario);
        var changed = Analyze(scenario, addition);

        Assert.Single(baseline.Facts.OfType<SpecificationScenarioFact>());
        changed.Diagnostics.ShouldBeEmpty();
        changed.Facts.Select(_ => _.Id).ShouldEqual(baseline.Facts.Select(_ => _.Id));
        Lower(changed).ShouldEqual(Lower(baseline));
    }

    static AdapterContribution Analyze(string scenario, string addition = "")
    {
        var compilation = Analyzed.Project("Projects", [], StartingStateScenarios.With(scenario, addition));
        Analyzed.ErrorsIn(compilation).ShouldBeEmpty();
        var project = SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation);
        return new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([project]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }

    static string Lower(AdapterContribution contribution)
    {
        var graph = new GenerationResolver().Resolve([contribution]);
        graph.Diagnostics.ShouldBeEmpty();
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        lowering.Diagnostics.ShouldBeEmpty();
        return new ScreenplayPrinter().Print(lowering.Application);
    }
}
