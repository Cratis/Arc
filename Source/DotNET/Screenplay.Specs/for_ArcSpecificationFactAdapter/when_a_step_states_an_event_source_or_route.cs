// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_step_states_an_event_source_or_route : Specification
{
    const string Slice = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;

        namespace Projects.Projects.Registration.RegisterProject;

        [EventType]
        public record ProjectRegistered(string Name);

        [Command]
        public record RegisterProject(string Name)
        {
            public ProjectRegistered Handle() => new(Name);
        }
        """;

    const string Seeded = """_scenario.Given.ForEventSource("project").Events(new ProjectRegistered("Prior"))""";

    const string Routed = """
        _scenario.EventScenario.EventSequence.Append("project", new ProjectRegistered("Prior"),
            eventStreamType: "Transactions", eventStreamId: "October", eventSourceType: "Account")
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_rejecting_an_empty_project_name;

        public class when_rejecting_an_empty_project_name
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            Result _result = null!;

            void Establish() => GIVEN;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject(""));

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
        }
        """;

    AdapterContribution _seeded = null!;
    AdapterContribution _unrepresentable = null!;
    AdapterContribution _routed = null!;

    void Because()
    {
        _seeded = Analyze(Seeded);
        _unrepresentable = Analyze(Seeded.Replace("\"project\"", "\"pro\\tject\"", StringComparison.Ordinal));
        _routed = Analyze(Routed);
    }

    [Fact] void should_have_no_adapter_diagnostics_for_a_source() => _seeded.Diagnostics.ShouldBeEmpty();
    [Fact] void should_carry_the_event_source_of_the_given_step() => Step(SpecificationStepPhase.Given).EventSource.ShouldEqual(new SpecificationEventSource { Kind = SpecificationValueKind.Text, Scalar = "project" });
    [Fact] void should_not_invent_an_event_source_for_the_command() => Step(SpecificationStepPhase.When).EventSource.ShouldBeNull();
    [Fact] void should_contribute_no_scenario_for_an_unrepresentable_source() => _unrepresentable.Facts.ShouldBeEmpty();
    [Fact] void should_locate_the_unrepresentable_source_diagnostic() => _unrepresentable.Diagnostics.Single(_ => _.Code == "ARCSP0001").Source.ShouldNotBeNull();
    [Fact] void should_contribute_no_scenario_for_a_route() => _routed.Facts.ShouldBeEmpty();
    [Fact] void should_locate_the_route_diagnostic() => _routed.Diagnostics.Single(_ => _.Code == "ARCSP0001").Source.ShouldNotBeNull();
    [Fact] void should_name_the_route_as_the_reason() => _routed.Diagnostics.Single(_ => _.Code == "ARCSP0001").Message.ShouldContain("route");

    static AdapterContribution Analyze(string given)
    {
        var compilation = Analyzed.Compile(
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Slice),
            ("Projects/Registration/RegisterProject/when_rejecting_an_empty_project_name.cs", Scenario.Replace("GIVEN", given, StringComparison.Ordinal)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ]);

        return new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation)]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }

    SpecificationStepDefinition Step(SpecificationStepPhase phase) =>
        _seeded.Facts.OfType<SpecificationStepFact>().Single(_ => _.Definition.Phase == phase).Definition;
}
