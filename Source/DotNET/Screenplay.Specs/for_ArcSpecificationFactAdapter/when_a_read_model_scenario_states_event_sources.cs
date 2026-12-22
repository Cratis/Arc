// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_read_model_scenario_states_event_sources : Specification
{
    const string ScenarioPath = "Projects/Overview/ListProjects/when_a_project_was_registered.cs";

    const string Event = """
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

    const string StateView = """
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Projections.ModelBound;
        using Projects.Projects.Registration.RegisterProject;

        namespace Projects.Projects.Overview.ListProjects;

        [ReadModel]
        [FromEvent<ProjectRegistered>]
        public record ProjectOverview
        {
            public string Name { get; init; } = string.Empty;
        }
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.ReadModels;
        using Cratis.Specifications;
        using Projects.Projects.Overview.ListProjects;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Overview.ListProjects.when_a_project_was_registered;

        public class when_a_project_was_registered : Specification
        {
            readonly EventSourceId _projectId = EventSourceId.New();
            readonly ReadModelScenario<ProjectOverview> _scenario = new();

            ReadModelSourceGivenBuilder<ProjectOverview> Held => _scenario.Given.ForEventSource("project");

            static EventSourceId NextId() => EventSourceId.New();

            async Task Establish()
            {
                FIRST;
                SECOND;
            }

            [Fact] void should_project_name() => _scenario.Instance!.Name.ShouldEqual("Screenplay");
        }
        """;

    const string Seed = """await _scenario.Given.ForEventSource("project").Events(new ProjectRegistered("Screenplay"))""";

    [Theory]
    [InlineData("ForEventSource")]
    [InlineData("ForEventSourceId")]
    public void should_carry_a_literal_event_source(string method)
    {
        var contribution = Analyze(Seed.Replace("ForEventSource", method, StringComparison.Ordinal));

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldEqual([Text("project")]);
    }

    [Fact]
    public void should_carry_two_literal_event_sources_in_order()
    {
        var contribution = Analyze(Seed, Seed.Replace("\"project\"", "\"other\"", StringComparison.Ordinal));

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldEqual([Text("project"), Text("other")]);
    }

    [Theory]
    [InlineData("""await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"))""", "_ = 0")]
    [InlineData(
        """await _scenario.Given.ForEventSource(_projectId).Events(new ProjectRegistered("Screenplay"))""",
        """await _scenario.Given.ForEventSource(_projectId).Events(new ProjectRegistered("Screenplay"))""")]
    public void should_state_no_source_for_one_fresh_identity(string first, string second)
    {
        var contribution = Analyze(first, second);

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldNotBeEmpty();
        Sources(contribution).All(_ => _ is null).ShouldBeTrue();
    }

    [Theory]
    [InlineData("_ = 0", """await _scenario.Given.ForEventSource(NextId()).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData(
        """_ = 0""",
        """await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay")); await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData(Seed, """await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("""_ = 0""", """await Held.Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("""_ = 0""", """await _scenario.Given.ForEventSource("project").OnStream().Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("""_ = 0""", """await _scenario.Given.ForEventSource("project").WithTags("tag").Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData(Seed, """await _scenario.Given.ForEventSource("project").ReadModel(new ProjectOverview { Name = "Screenplay" })""")]
    public void should_block_at_the_step_that_loses_identity(string first, string second)
    {
        var contribution = Analyze(first, second);

        contribution.Facts.ShouldBeEmpty();
        var diagnostic = contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001");
        diagnostic.Source!.StartLine.ShouldEqual(Array.FindIndex(Scenario.Split('\n'), line => line.Contains("SECOND", StringComparison.Ordinal)) + 1);
    }

    [Fact]
    public void should_leave_the_document_reader_unchanged()
    {
        var compilation = Compile(Seed, Seed.Replace("\"project\"", "\"other\"", StringComparison.Ordinal));
        var type = compilation.GetTypeByMetadataName("Projects.Projects.Overview.ListProjects.when_a_project_was_registered.when_a_project_was_registered")!;

        var specification = new SpecificationReader(new SemanticModels([compilation]), new ScreenplayDiagnostics()).Read(type, "when a project was registered");

        specification!.Given.Count().ShouldEqual(2);
        specification.Given.All(_ => _.For is null).ShouldBeTrue();
    }

    [Fact]
    public void should_not_lower_a_source_without_its_identity_type()
    {
        var graph = new GenerationResolver().Resolve([Analyze(Seed)]);
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");

        graph.Diagnostics.Any(_ => _.Code == "GEN0100").ShouldBeTrue();
        lowering.Application.Modules.SelectMany(_ => _.Features).SelectMany(_ => _.Slices).SelectMany(_ => _.Specifications).ShouldBeEmpty();
    }

    static SpecificationEventSource Text(string value) => new() { Kind = SpecificationValueKind.Text, Scalar = value };

    static IEnumerable<SpecificationEventSource?> Sources(AdapterContribution contribution) =>
        contribution.Facts.OfType<SpecificationStepFact>()
            .Where(_ => _.Definition.Kind == SpecificationStepKind.Event)
            .OrderBy(_ => _.Definition.Key.Index)
            .Select(_ => _.Definition.EventSource);

    static Compilation Compile(string first, string second) => Analyzed.Compile(
    [
        ("Projects/Registration/RegisterProject/ProjectRegistered.cs", Event),
        ("Projects/Overview/ListProjects/ProjectOverview.cs", StateView),
        (ScenarioPath, Scenario.Replace("FIRST", first, StringComparison.Ordinal).Replace("SECOND", second, StringComparison.Ordinal)),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ]);

    static AdapterContribution Analyze(string first, string second = "_ = 0") =>
        new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, Compile(first, second))]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
}
