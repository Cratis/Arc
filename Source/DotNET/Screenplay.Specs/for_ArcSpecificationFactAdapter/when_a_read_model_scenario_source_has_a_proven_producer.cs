// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Arc.Screenplay.Verification;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_read_model_scenario_source_has_a_proven_producer
{
    const string EventSource = "project-1";
    const string ReturnsEvent = "public ProjectRegistered Handle() => new(Id, Label);";
    const string ReturnsPlainEvent = "public ProjectRegistered Handle() => new(Id.ToString()!, Label);";
    const string PlainInputs = "[Key] string Id, string Label";
    const string FreshSeed = """await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("project-1", "Screenplay"));""";
    const string Seed = """await _scenario.Given.ForEventSource("project-1").Events(new ProjectRegistered("project-1", "Screenplay"));""";
    const string ArchivedSeed = """await _scenario.Given.ForEventSource("project-1").Events(new ProjectArchived("Screenplay"));""";

    const string ViewInputs = "string ProjectId, string Label";

    const string Usings = """
        #nullable enable
        using System;
        using Cratis.Arc.Chronicle.Commands;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Compliance.GDPR;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;
        using Cratis.Chronicle.ProtectedValues;
        using Cratis.Concepts;

        namespace Projects.Projects.Registration.RegisterProject;

        """;

    const string View = """
        #nullable enable
        using System.Threading.Tasks;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Projections.ModelBound;
        using Cratis.Chronicle.ReadModels;
        using Projects.Projects.Registration.RegisterProject;

        namespace Projects.Projects.Overview.ListProjects;

        [ReadModel]
        [FromEvent<ProjectRegistered>]
        public record ProjectOverview(string ProjectId, string Label)
        {
            public static async Task<ProjectOverview?> ProjectById(IReadModels readModels, string projectId) =>
                await readModels.GetInstanceById<ProjectOverview>((EventSourceId)projectId);
        }
        """;

    const string ViewScenario = """
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.ReadModels;
        using Cratis.Specifications;
        using Projects.Projects.Overview.ListProjects;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Overview.ListProjects.Specs;

        public class when_a_project_was_registered : Specification
        {
            readonly ReadModelScenario<ProjectOverview> _scenario = new();

            async Task Establish()
            {
                SEEDS
            }

            [Fact] void should_project_identifier() => _scenario.Instance!.ProjectId.ShouldEqual("project-1");
            [Fact] void should_project_label() => _scenario.Instance!.Label.ShouldEqual("Screenplay");
            ASSERTION
        }
        """;

    const string QueryScenario = """
        #nullable enable
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.ReadModels;
        using Cratis.Specifications;
        using NSubstitute;
        using Projects.Projects.Overview.ListProjects;
        using Xunit;

        namespace Projects.Projects.Overview.ListProjects.when_project_by_id_is_queried;

        public class when_project_by_id_is_queried : Specification
        {
            readonly IReadModels _readModels = Substitute.For<IReadModels>();
            readonly ProjectOverview _expected = new("project-1", "Screenplay");
            ProjectOverview? _result;

            void Establish() => _readModels.GetInstanceById<ProjectOverview>((EventSourceId)"project-1").Returns(_expected);

            async Task Because() => _result = await ProjectOverview.ProjectById(_readModels, "project-1");

            [Fact] void should_return_the_expected_read_model() => _result.ShouldEqual(_expected);
        }
        """;

    const string CommandScenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Cratis.Specifications;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.Specs;

        public class when_rejecting_registration : Specification
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject("rejected", "Screenplay"EXTRA)INITIALIZER);

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_the_scenario_with_its_source(bool concepts)
    {
        var (_, diagnostics, application) = Lower(concepts ? Analyze(ConceptFixture) : Analyze(new()));

        diagnostics.ShouldBeEmpty();
        ((LiteralExpressionSyntax)ViewScenarios(application).Single().Given.Single().For!).Value.ShouldEqual(EventSource);
        application.Concepts.Select(_ => _.Name).ShouldEqual(concepts ? ["ProjectId"] : []);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void should_recover_a_document_that_binds(bool concepts, bool lowercase)
    {
        var source = Print(BindableFixture(concepts, lowercase));

        var verification = new ScreenplayVerifier().Verify(source);

        source.ShouldContain($"for \"{EventSource}\"");
        verification.Errors.ShouldBeEmpty();
        verification.BindingDiagnostics.Where(_ => _.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    [Fact]
    public void should_declare_the_same_artifacts_as_without_a_stated_source()
    {
        var stated = Analyze(new());
        var unstated = Analyze(new() { Seeds = FreshSeed });

        Declarations(Lower(stated).Application).ShouldEqual(Declarations(Lower(unstated).Application));
        ArtifactsAndPlacements(stated).ShouldEqual(ArtifactsAndPlacements(unstated));
        ViewScenarios(Lower(stated).Application).Count().ShouldEqual(1);
    }

    [Fact]
    public void should_find_the_producer_in_another_application_project()
    {
        var (_, diagnostics, application) = Lower(Analyze(new() { SeparateProducer = true }));

        diagnostics.ShouldBeEmpty();
        ViewScenarios(application).Count().ShouldEqual(1);
    }

    [Fact]
    public void should_state_production_of_only_the_sourced_event()
    {
        var contribution = Analyze(new()
        {
            Events = "[EventType] public record ProjectArchived(string Label);",
            Handler = "public (ProjectRegistered, ProjectArchived) Handle() => (new(Id, Label), new(Label));"
        });

        contribution.Facts.OfType<RelationshipFact>().Where(_ => _.Definition.Key.Kind == RelationshipKind.Produces)
            .Select(_ => _.Definition.Key.Target.Value.Split('.')[^1]).ShouldEqual(["ProjectRegistered"]);
        ViewScenarios(Lower(contribution).Application).Count().ShouldEqual(1);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void should_contribute_the_same_evidence_in_any_order(bool reverseProjects, bool reverseScenarios)
    {
        var expected = IdentityEvidence(Analyze(ConceptFixture));
        var actual = IdentityEvidence(Analyze(ConceptFixture with { ReverseProjects = reverseProjects, ReverseScenarios = reverseScenarios }));

        expected.ShouldNotBeEmpty();
        actual.ShouldEqual(expected);
    }

    [Fact]
    public void should_leave_out_a_scenario_whose_producer_has_no_command_scenario()
    {
        var contribution = Analyze(new() { WithCommandScenario = false });

        ShouldBeLeftOut(contribution);
        contribution.Facts.OfType<ArtifactFact>().Any(_ => _.Definition.Key.Kind == ArtifactKind.Command).ShouldBeFalse();
        Lower(contribution).Diagnostics.Any(_ => _.Code == "GEN0009").ShouldBeFalse();
    }

    [Theory]
    [InlineData("[Command] public record ImportProject([Key] string Id, string Label) { public ProjectRegistered Handle() => new(Id, Label); }")]
    [InlineData("[Command] public record ImportProject([Key] Guid Id, string Label) { public ProjectRegistered Handle() => new(Id.ToString(), Label); }")]
    [InlineData("[Command] public record ImportProject([Key] string Id, string Label) { public (ProjectRegistered, EventSourceId) Handle() => (new(Id, Label), Id); }")]
    [InlineData("[Command] public record ImportProject(string Label) { public ProjectRegistered Handle() => new(Label, Label); }")]
    [InlineData("[Command] public record ImportProject([Key] string Id, string Label) { public object Handle() => new ProjectRegistered(Id, Label); }")]
    public void should_leave_out_a_scenario_with_several_producers(string otherProducer) =>
        ShouldBeLeftOut(Analyze(new() { Declarations = otherProducer }));

    [Theory]
    [InlineData(PlainInputs, "public (ProjectRegistered, EventSourceId) Handle() => (new(Id, Label), Id);", "")]
    [InlineData("string Id, string Label", ReturnsEvent, "")]
    [InlineData("[Key] string Id, [Key] string Label", ReturnsEvent, "")]
    [InlineData("[Key] string? Id, string Label", "public ProjectRegistered Handle() => new(Id!, Label);", "")]
    [InlineData("EventSourceId Id, string Label", ReturnsPlainEvent, "")]
    [InlineData(
        "[Key] ProjectId<int> Id, string Label",
        ReturnsPlainEvent,
        "public record ProjectId<T>(string Value) : ConceptAs<string>(Value) { public static implicit operator ProjectId<T>(string value) => new(value); }")]
    public void should_leave_out_a_scenario_whose_producer_does_not_prove_the_source(string inputs, string handler, string declarations) =>
        ShouldBeLeftOut(Analyze(new() { Inputs = inputs, Handler = handler, Declarations = declarations }));

    [Fact]
    public void should_leave_out_a_scenario_whose_producer_the_document_cannot_state() =>
        ShouldBeLeftOut(Analyze(new()
        {
            Inputs = "[Key] string Id, string Label, ProjectKind Kind",
            Declarations = "public enum ProjectKind { Normal, Internal }",
            ExtraArgument = ", ProjectKind.Normal"
        }));

    [Theory]
    [InlineData("PII", false)]
    [InlineData("Encrypted", false)]
    [InlineData("NotAudited", false)]
    [InlineData("PII", true)]
    [InlineData("Encrypted", true)]
    [InlineData("NotAudited", true)]
    public void should_leave_out_a_scenario_whose_producer_has_a_marked_identifier(string marking, bool onConcept)
    {
        var contribution = onConcept
            ? Analyze(new()
            {
                Inputs = "[Key] ProjectId Id, string Label",
                Handler = ReturnsPlainEvent,
                Declarations = $$"""
                    public record ProjectId([property: {{marking}}] string Raw) : ConceptAs<string>(Raw)
                    {
                        public static implicit operator ProjectId(string value) => new(value);
                    }

                    public record MarkedUse([property: {{marking}}] ProjectId Id);
                    """
            })
            : Analyze(new() { Inputs = $"[Key, {marking}] string Id, string Label" });

        ShouldBeLeftOut(contribution);
        Lower(contribution).Diagnostics.Any(_ => _.ToString()!.Contains(EventSource, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("public ProjectRegistered Handle() => new(Id, Label);", "label = label")]
    [InlineData("public ProjectRegistered Handle() => new(Label: Title, Id: Id);", "label = title")]
    [InlineData("public ProjectRegistered Handle() => new(Id, Id) { Label = Title };", "label = title")]
    [InlineData("public ProjectRegistered Handle() => Id == \"a\" ? new(Id, Title) : new(Id, Title);", "label = title")]
    [InlineData("public Cratis.Monads.Result<ProjectRegistered, string> Handle() { if (Id == \"a\") { return \"refused\"; } return new ProjectRegistered(Id, Title); }", "label = title")]
    public void should_map_each_event_property_from_the_command_property_it_is_constructed_from(string handler, string expected)
    {
        var source = Print(BindableFixture(false) with { Inputs = "[Key] string Id, string Label, string Title", Handler = handler, ExtraArgument = ", \"Title\"" });

        source.ShouldContain("id = id");
        source.ShouldContain(expected);
        var verification = new ScreenplayVerifier().Verify(source);
        verification.Errors.ShouldBeEmpty();
        verification.BindingDiagnostics.Where(_ => _.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("public ProjectRegistered Handle() => new(Id, Label.ToUpperInvariant());", "string Label")]
    [InlineData("public ProjectRegistered Handle() => new(Id, \"fixed\");", "string Label")]
    [InlineData("public ProjectRegistered Handle() => new(Id, Guid.NewGuid().ToString());", "string Label")]
    [InlineData("static string Copy(string value) => value; public ProjectRegistered Handle() => new(Id, Copy(Label));", "string Label")]
    [InlineData("public ProjectRegistered Handle() => Id == \"a\" ? new(Id, Label) : new(Id, Id);", "string Label")]
    [InlineData("public ProjectRegistered Handle() => new(Id, Label) { Label = \"fixed\" };", "string Label")]
    [InlineData("public ProjectRegistered Handle() => new(Id, Label.Value);", "ProjectLabel Label")]
    [InlineData("public ProjectRegistered Handle() => new(Id, Label);", "ProjectLabel Label")]
    public void should_leave_out_a_scenario_when_a_required_event_property_has_no_proven_mapping(string handler, string label) =>
        ShouldBeLeftOut(Analyze(new()
        {
            Inputs = $"[Key] string Id, {label}",
            Handler = handler,
            Declarations = IdentityScenarios.Concepts,
            ExtraArgument = string.Empty
        }));

    [Theory]
    [InlineData("public string Title { get; init; } = string.Empty;", "", 1)]
    [InlineData(
        "public partial string Title { get; init; }",
        "public partial record RegisterProject { string _title = string.Empty; public partial string Title { get => _title.Trim(); init => _title = value; } }",
        0)]
    public void should_map_a_command_property_only_when_no_other_part_implements_it(string property, string implementation, int expected) =>
        ViewScenarios(Lower(Analyze(new()
        {
            Handler = $"{property} public ProjectRegistered Handle() => new(Id, Title);",
            Declarations = implementation,
            Initializer = " { Title = \"Title\" }"
        })).Application).Count().ShouldEqual(expected);

    [Theory]
    [InlineData("public string Label { get; init; }", "", false, 1)]
    [InlineData("public string Label { get; init; }", "", true, 1)]
    [InlineData(
        "public partial string Label { get; init; }",
        "public partial record ProjectRegistered { public partial string Label { get; init => field = value.Trim(); } }",
        false,
        0)]
    [InlineData(
        "public partial string Label { get; init; }",
        "public partial record ProjectRegistered { public partial string Label { get; init => field = value.Trim(); } }",
        true,
        0)]
    public void should_map_an_event_property_only_when_no_other_part_implements_it(string property, string implementation, bool separateReferences, int expected) =>
        ViewScenarios(Lower(Analyze(new()
        {
            SeparateProducer = separateReferences,
            SeparateReferences = separateReferences,
            EventInputs = "string Id",
            Events = $"public partial record ProjectRegistered {{ {property} }}\n{implementation}",
            Handler = "public ProjectRegistered Handle() => new(Id) { Label = Label };",
            Seeds = Seed.Replace("\"project-1\", \"Screenplay\")", "\"project-1\") { Label = \"Screenplay\" }", StringComparison.Ordinal)
        })).Application).Count().ShouldEqual(expected);

    [Fact]
    public void should_refuse_a_scenario_whose_read_model_property_names_collide()
    {
        var contribution = Analyze(new()
        {
            ViewInputs = "string ProjectId, string Label, string label",
            ExtraAssertion = "[Fact] void should_project_other_label() => _scenario.Instance!.label.ShouldEqual(\"Other\");"
        });

        contribution.Diagnostics.Single().Message.ShouldContain("two properties of 'ProjectOverview' normalize to the same semantic property name");
        ViewScenarios(Lower(contribution).Application).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("PII")]
    [InlineData("Encrypted")]
    [InlineData("NotAudited")]
    public void should_state_nothing_about_marked_values_that_are_left_out(string marking)
    {
        var contribution = Analyze(new()
        {
            Inputs = $"[Key] string Id, [{marking}] string Label",
            EventInputs = $"string Id, [{marking}] string Label",
            MarkedValues = MarkedScenarioValues.LeaveOut
        });

        var (_, diagnostics, application) = Lower(contribution);
        var written = new ScreenplayPrinter().Print(application) + string.Join('\n', diagnostics);
        written.ShouldNotContain(EventSource);
        written.ShouldNotContain("Screenplay\"");
        ViewScenarios(application).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(MarkedScenarioValues.LeaveOut, false)]
    [InlineData(MarkedScenarioValues.Keep, true)]
    public void should_recover_a_marked_identifier_only_when_marked_values_are_kept(MarkedScenarioValues? setting, bool recovered)
    {
        var contribution = Analyze(new() { Inputs = "[Key, PII] string Id, string Label", MarkedValues = setting });

        var (_, diagnostics, application) = Lower(contribution);
        ViewScenarios(application).Count().ShouldEqual(recovered ? 1 : 0);
        string.Join('\n', diagnostics).ShouldNotContain(EventSource);
    }

    [Fact]
    public void should_leave_out_a_scenario_when_only_one_of_its_events_has_a_proven_producer() =>
        ShouldBeLeftOut(Analyze(new()
        {
            Events = "[EventType] public record ProjectArchived(string Label);",
            Handler = "public (ProjectRegistered, ProjectArchived) Handle() => (new(Id, Label), new(Label));",
            Declarations = "[Command] public record ArchiveProject([Key] string Id, string Label) { public ProjectArchived Handle() => new(Label); }",
            Seeds = Seed + ArchivedSeed
        }));

    static Fixture ConceptFixture => new()
    {
        Inputs = "[Key] ProjectId Id, string Label",
        EventInputs = "ProjectId Id, string Label",
        Events = """
            public record ProjectId(string Value) : ConceptAs<string>(Value)
            {
                public static implicit operator ProjectId(string value) => new(value);
            }
            """
    };

    /// <summary>
    /// Describes an application whose whole document binds, so that a binding error can only come from the recovered source.
    /// </summary>
    /// <param name="concepts">Whether the identifier is a concept.</param>
    /// <param name="lowercase">Whether the command and event declare their properties in lowercase.</param>
    /// <returns>The application, with the query its read model needs to be identified.</returns>
    static Fixture BindableFixture(bool concepts, bool lowercase = false)
    {
        var fixture = (concepts ? ConceptFixture : new()) with { WithQueryScenario = true };
        return lowercase
            ? fixture with
            {
                Inputs = "[Key] string id, string label",
                EventInputs = "string id, string label",
                Handler = "public ProjectRegistered Handle() => new(id, label);"
            }
            : fixture;
    }

    static string Print(Fixture fixture)
    {
        var (_, diagnostics, application) = Lower(Analyze(fixture));
        diagnostics.ShouldBeEmpty();
        return new ScreenplayPrinter().Print(application);
    }

    static void ShouldBeLeftOut(AdapterContribution contribution)
    {
        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.Where(IdentityScenarios.IsIdentityFact).ShouldBeEmpty();
        var (_, diagnostics, application) = Lower(contribution);
        diagnostics.Any(_ => _.Code == "GEN0100").ShouldBeTrue();
        ViewScenarios(application).ShouldBeEmpty();
    }

    static IEnumerable<(FactId Id, Evidence Evidence)> IdentityEvidence(AdapterContribution contribution) =>
        [.. contribution.Facts.Where(IdentityScenarios.IsIdentityFact).OrderBy(_ => _.Id.Value, StringComparer.Ordinal).Select(_ => (_.Id, _.Evidence))];

    static IEnumerable<string> ArtifactsAndPlacements(AdapterContribution contribution) =>
        [.. contribution.Facts.Where(_ => _ is ArtifactFact or ArtifactPlacementFact).Select(_ => _.Id.Value).Order(StringComparer.Ordinal)];

    static IEnumerable<SliceSyntax> Slices(ApplicationSyntax application) => application.Modules.SelectMany(_ => _.Features).SelectMany(_ => _.Slices);

    static IEnumerable<SpecificationSyntax> ViewScenarios(ApplicationSyntax application) =>
        Slices(application).Where(_ => _.Name == "ListProjects").SelectMany(_ => _.Specifications);

    static IEnumerable<string> Declarations(ApplicationSyntax application) =>
        [.. Slices(application).SelectMany(slice => slice.Commands.Select(_ => _.Name).Concat(slice.Events.Select(_ => _.Name)).Prepend(string.Empty).Select(name => $"{slice.Name}/{name}"))];

    static (ResolvedApplicationGraph Graph, IReadOnlyList<GenerationDiagnostic> Diagnostics, ApplicationSyntax Application) Lower(AdapterContribution contribution)
    {
        var graph = new GenerationResolver().Resolve([contribution]);
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        return (graph, [.. contribution.Diagnostics, .. graph.Diagnostics, .. lowering.Diagnostics], lowering.Application);
    }

    static AdapterContribution Analyze(Fixture fixture)
    {
        (string Path, string Text) events = (
            "Projects/Registration/RegisterProject/ProjectRegistered.cs",
            $"{Usings}\n[EventType] public partial record ProjectRegistered({fixture.EventInputs});\n{fixture.Events}");
        (string Path, string Text) command = (
            "Projects/Registration/RegisterProject/RegisterProject.cs",
            $"{Usings}\n[Command] public partial record RegisterProject({fixture.Inputs}) {{ {fixture.Handler} }}\n{fixture.Declarations}");
        (string Path, string Text) view = ("Projects/Overview/ListProjects/ProjectOverview.cs", View.Replace(ViewInputs, fixture.ViewInputs, StringComparison.Ordinal));

        var contracts = Analyzed.Project("Projects", [], fixture.SeparateProducer ? [events, view] : [events, command, view]);
        var applications = fixture.SeparateProducer
            ? new[] { contracts, Commands(Analyzed.Project("Projects.Commands", [contracts.ToMetadataReference()], command)) }
            : [contracts];
        MetadataReference[] references = [.. applications.Select(_ => _.ToMetadataReference())];

        var scenarios = new List<Compilation>
        {
            Scenario(
                "Projects.ViewSpecs",
                "Projects/Overview/ListProjects/when_a_project_was_registered.cs",
                ViewScenario.Replace("SEEDS", fixture.Seeds, StringComparison.Ordinal)
                    .Replace("ASSERTION", fixture.ExtraAssertion, StringComparison.Ordinal))
        };
        if (fixture.WithQueryScenario)
        {
            scenarios.Add(Scenario("Projects.QuerySpecs", "Projects/Overview/ListProjects/when_project_by_id_is_queried.cs", QueryScenario));
        }

        if (fixture.WithCommandScenario)
        {
            // The project name decides which scenario is read first when the analysis orders projects by name.
            var name = fixture.ReverseScenarios ? "Projects.ACommandSpecs" : "Projects.ZCommandSpecs";
            scenarios.Insert(
                fixture.ReverseScenarios ? 0 : scenarios.Count,
                Scenario(
                    name,
                    "Projects/Registration/RegisterProject/when_rejecting_registration.cs",
                    CommandScenario.Replace("EXTRA", fixture.ExtraArgument, StringComparison.Ordinal)
                        .Replace("INITIALIZER", fixture.Initializer, StringComparison.Ordinal)));
        }

        var projects = applications.Select(_ => SourceProjects.Create(_.AssemblyName!, DotNetProjectRole.Application, _))
            .Concat(scenarios.Select(_ => SourceProjects.Create(_.AssemblyName!, DotNetProjectRole.Specifications, _)))
            .ToArray();
        projects.SelectMany(_ => _.Compilation.GetDiagnostics()).Where(_ => _.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        return new ArcSpecificationFactAdapter { MarkedScenarioValues = fixture.MarkedValues }.Analyze(
            new DotNetAnalysisContext(fixture.ReverseProjects ? projects.Reverse() : projects),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });

        Compilation Commands(Compilation compilation) =>
            fixture.SeparateReferences ? IdentityScenarios.WithSeparateReferences(compilation) : compilation;

        Compilation Scenario(string name, string path, string source) =>
            Analyzed.Project(name, references, (path, source), (IntegrationTesting.Path, IntegrationTesting.Source));
    }

    sealed record Fixture
    {
        public string Inputs { get; init; } = PlainInputs;
        public string Handler { get; init; } = ReturnsEvent;
        public string EventInputs { get; init; } = "string Id, string Label";
        public string ViewInputs { get; init; } = when_a_read_model_scenario_source_has_a_proven_producer.ViewInputs;
        public string Events { get; init; } = string.Empty;
        public string Declarations { get; init; } = string.Empty;
        public string Seeds { get; init; } = Seed;
        public string ExtraArgument { get; init; } = string.Empty;
        public string Initializer { get; init; } = string.Empty;
        public string ExtraAssertion { get; init; } = string.Empty;
        public MarkedScenarioValues? MarkedValues { get; init; }
        public bool WithQueryScenario { get; init; }
        public bool WithCommandScenario { get; init; } = true;
        public bool SeparateProducer { get; init; }
        public bool SeparateReferences { get; init; }
        public bool ReverseProjects { get; init; }
        public bool ReverseScenarios { get; init; }
    }
}
