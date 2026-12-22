// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_states_identity_the_facts_cannot_retain : Specification
{
    const string ScenarioPath = "Projects/Registration/RegisterProject/when_rejecting_a_duplicate.cs";

    const string Slice = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;

        namespace Projects.Projects.Registration.RegisterProject;

        [EventType]
        public record ProjectRegistered(string Name);

        [Command]
        public record RegisterProject([Key] string Name)
        {
            public ProjectRegistered Handle() => new(Name);
        }

        public record ProjectOverview(string Name);
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_rejecting_a_duplicate;

        public class when_rejecting_a_duplicate
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            readonly EventSourceId _otherId = EventSourceId.New();
            Result _result = null!;

            CommandScenarioSourceGivenBuilder<RegisterProject> Held => _scenario.Given.ForEventSource("other");

            void Establish() => GIVEN;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject("project"));

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
        }
        """;

    [Theory]
    [InlineData("""_scenario.Given.ForEventSource("project").OnRoute(new object()).Events(new ProjectRegistered("Prior"))""")]
    [InlineData("""Held.Events(new ProjectRegistered("Prior"))""")]
    public void should_block_at_the_step_that_loses_identity(string given)
    {
        var contribution = Analyze(given);

        contribution.Facts.ShouldBeEmpty();
        var diagnostic = contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001");
        diagnostic.Source!.StartLine.ShouldEqual(Array.FindIndex(Scenario.Split('\n'), line => line.Contains("void Establish()", StringComparison.Ordinal)) + 1);
    }

    [Theory]
    [InlineData("""_scenario.Given.ForEventSource(_otherId).Events(new ProjectRegistered("Prior"))""")]
    [InlineData("_scenario.AllowGeneration()")]
    [InlineData("""_scenario.PinGeneratedValue("receipt", "pinned")""")]
    public void should_block_the_scenario(string given)
    {
        var contribution = Analyze(given);

        contribution.Facts.ShouldBeEmpty();
        contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
    }

    [Theory]
    [InlineData("""_scenario.Given.ForEventSource("other").ReadModel(new ProjectOverview("Prior"))""")]
    [InlineData("""_scenario.Given.ForEventSource("project").OnRoute(new object()).ReadModel(new ProjectOverview("Prior"))""")]
    public void should_block_at_a_read_model_seed_that_loses_identity(string given)
    {
        var contribution = Analyze(given, withPins: false);

        contribution.Facts.ShouldBeEmpty();
        var diagnostic = contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001");
        diagnostic.Source!.StartLine.ShouldEqual(Array.FindIndex(Scenario.Split('\n'), line => line.Contains("void Establish()", StringComparison.Ordinal)) + 1);
    }

    [Fact]
    public void should_not_block_on_a_read_model_seeded_for_the_command_itself()
    {
        var contribution = Analyze("""_scenario.Given.ForEventSource("project").ReadModel(new ProjectOverview("Prior"))""", withPins: false);

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationStepFact>().Count(_ => _.Definition.Kind == SpecificationStepKind.ReadModel).ShouldEqual(1);
    }

    [Fact]
    public void should_not_block_on_the_source_of_the_command_itself()
    {
        var contribution = Analyze("""_scenario.Given.ForEventSource("project").Events(new ProjectRegistered("Prior"))""", withPins: false);

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationStepFact>()
            .Single(_ => _.Definition.Phase == SpecificationStepPhase.Given).Definition.EventSource.ShouldBeNull();
    }

    [Fact]
    public void should_not_block_on_a_read_model_seeded_for_the_held_identity_of_the_command()
    {
        var contribution = AnalyzeHeldIdentity("X");

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationStepFact>().Count(_ => _.Definition.Kind == SpecificationStepKind.ReadModel).ShouldEqual(1);
    }

    [Fact]
    public void should_block_when_the_held_identity_of_the_command_is_not_forwarded_unchanged()
    {
        var contribution = AnalyzeHeldIdentity("\"p\" + X");

        contribution.Facts.ShouldBeEmpty();
        contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
    }

    static AdapterContribution AnalyzeHeldIdentity(string forwarded)
    {
        const string positional = """
            public record RegisterProject([Key] string Name)
            {
            """;
        const string holdingIdentity = """
            public record RegisterProject
            {
                public RegisterProject(string name, string id) => Name = name;

                public string Name { get; }

                [Key] public ProjectId Id { get; } = new("x");

            """;
        var slice = Slice.Replace(positional, holdingIdentity, StringComparison.Ordinal) +
            $"\npublic record ProjectId(string X) : EventSourceId<string>({forwarded});";
        var scenario = Scenario
            .Replace("Result _result = null!;", """Result _result = null!; readonly RegisterProject _command = new("project", "x");""", StringComparison.Ordinal)
            .Replace("""Execute(new RegisterProject("project"))""", "Execute(_command)", StringComparison.Ordinal);

        return Analyze("""_scenario.Given.ForEventSource(_command.Id).ReadModel(new ProjectOverview("Prior"))""", withPins: false, slice, scenario);
    }

    static AdapterContribution Analyze(string given, bool withPins = true, string slice = Slice, string scenario = Scenario)
    {
        var compilation = Analyzed.Compile(
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", slice),
            (ScenarioPath, scenario.Replace("GIVEN", given, StringComparison.Ordinal)),
            ("Testing/Pins.cs", withPins ? GeneratedValueSources.Pins : string.Empty),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ]);

        return new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation)]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }
}
