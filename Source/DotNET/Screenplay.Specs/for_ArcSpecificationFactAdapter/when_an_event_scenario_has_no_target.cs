// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_an_event_scenario_has_no_target : Specification
{
    const string Event = """
        using Cratis.Chronicle.Events;

        namespace Projects.Projects.Registration.RegisterProject;

        [EventType]
        public record ProjectRegistered(string Name);
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_a_project_is_appended;

        public class when_a_project_is_appended
        {
            readonly EventScenario _scenario = new();

            async Task Because() => await _scenario.When.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"));

            [Fact] void should_have_appended() => _scenario.EventSequence.ShouldHaveTailSequenceNumber(1);
        }
        """;

    DotNetAnalysisContext _context;
    bool _canAnalyze;
    AdapterContribution _contribution;

    void Establish() => _context = new([SourceProjects.Create("Projects", DotNetProjectRole.Application, Analyzed.Compile(
    [
        ("Projects/Registration/RegisterProject/ProjectRegistered.cs", Event),
        ("Projects/Registration/RegisterProject/when_a_project_is_appended.cs", Scenario),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ]))]);

    void Because()
    {
        var adapter = new ArcSpecificationFactAdapter();
        _canAnalyze = adapter.CanAnalyze(_context);
        _contribution = adapter.Analyze(_context, new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }

    [Fact] void should_analyze_the_project() => _canAnalyze.ShouldBeTrue();
    [Fact] void should_contribute_no_facts() => _contribution.Facts.ShouldBeEmpty();
    [Fact] void should_report_the_scenario_once() => _contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
    [Fact] void should_locate_the_report() => _contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001").Source!.Path.ShouldContain("when_a_project_is_appended");
}
