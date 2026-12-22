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
        using System;
        using System.Threading.Tasks;
        using Cratis.Chronicle.Compliance.GDPR;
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

            MEMBERS

            async Task Establish()
            {
                FIRST;
                SECOND;
            }

            [Fact] void should_project_name() => _scenario.Instance!.Name.ShouldEqual("Screenplay");
        }

        TYPES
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
        "_ = 0",
        """await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay")); await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData(Seed, """await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("_ = 0", """await Held.Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("_ = 0", """await _scenario.Given.ForEventSource("project").OnStream().Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("_ = 0", """await _scenario.Given.ForEventSource("project").WithTags("tag").Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData("_ = 0", """var id = EventSourceId.New(); id = EventSourceId.New(); await _scenario.Given.ForEventSource(id).Events(new ProjectRegistered("Screenplay"))""")]
    [InlineData(Seed, """await _scenario.Given.ForEventSource("project").ReadModel(new ProjectOverview { Name = "Screenplay" })""")]
    [InlineData("_ = 0", """var x = EventSourceId.New(); x = "fixed"; var id = x; await _scenario.Given.ForEventSource(id).Events(new ProjectRegistered("Screenplay"))""")]
    public void should_block_at_the_step_that_loses_identity(string first, string second)
    {
        var contribution = Analyze(first, second);

        contribution.Facts.ShouldBeEmpty();
        BlockedLine(contribution).ShouldEqual(SecondStepLine);
    }

    [Theory]
    [InlineData("""readonly EventSourceId _id = EventSourceId.New(); public when_a_project_was_registered() { _id = "fixed"; }""", "_id")]
    [InlineData("readonly EventSourceId _id = EventSourceId.New(); public when_a_project_was_registered() { _id = null!; }", "_id")]
    [InlineData("""readonly EventSourceId _id = EventSourceId.New(); public when_a_project_was_registered() { (_id, _) = ("fixed", 0); }""", "_id")]
    [InlineData("""readonly EventSourceId _id = EventSourceId.New(); public when_a_project_was_registered() => Fix(out _id); static void Fix(out EventSourceId id) => id = "fixed";""", "_id")]
    [InlineData("""readonly EventSourceId _id = EventSourceId.New(); public when_a_project_was_registered() { _id = "fixed"; }""", "local")]
    [InlineData("""readonly EventSourceId _id = "project"; public when_a_project_was_registered() { (_id, _) = ("fixed", 0); }""", "_id")]
    public void should_block_an_identity_that_is_written_again(string members, string source)
    {
        var seed = Seed.Replace("\"project\"", source, StringComparison.Ordinal);
        var contribution = Analyze("_ = 0", source == "local" ? $"var local = _id; {seed}" : seed, members);

        contribution.Facts.ShouldBeEmpty();
        BlockedLine(contribution).ShouldEqual(SecondStepLine);
    }

    [Theory]
    [InlineData("Fixtures.Owner", "", """public static class Fixtures { [PII] public static string Owner { get; } = "secret-owner"; }""")]
    [InlineData("_owner", "readonly EventSourceId _owner = Fixtures.Owner;", """public static class Fixtures { [PII] public static string Owner { get; } = "secret-owner"; }""")]
    [InlineData("""new OwnerId("secret-owner")""", "", "[PII] public record OwnerId(string Value) : EventSourceId<string>(Value);")]
    [InlineData("_owner", """readonly OwnerId _owner = new("secret-owner");""", "[PII] public record OwnerId(string Value) : EventSourceId<string>(Value);")]
    [InlineData("""new OwnerId("secret-owner")""", "", "public record OwnerId([property: Cratis.Arc.Chronicle.Commands.NotAudited] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("_owner", """readonly OwnerId _owner = new("secret-owner");""", "public record OwnerId([property: Cratis.Arc.Chronicle.Commands.NotAudited] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("""new OwnerId("secret-owner")""", "", "public record OwnerId : EventSourceId<string> { public OwnerId([PII] string raw) : base(raw) { } }")]
    [InlineData("""new ChildId("secret-owner")""", "", "public record ChildId(string Input) : BaseId(Input); public record BaseId([property: PII] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("""new ChildId("secret-owner")""", "", "public record ChildId(string Input) : BaseId(Input); public record BaseId([property: Cratis.Chronicle.ProtectedValues.Encrypted] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("""new ChildId("secret-owner")""", "", "public record ChildId(string Input) : BaseId(Input); public record BaseId([property: Cratis.Arc.Chronicle.Commands.NotAudited] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("""new ChildId("secret-owner")""", "", "public record ChildId(string Input) : BaseId(Input); public record BaseId : EventSourceId<string> { public BaseId([PII] string raw) : base(raw) { } }")]
    [InlineData("_owner", """readonly ChildId _owner = new("secret-owner");""", "public record ChildId(string Input) : MiddleId(Input); public record MiddleId(string Between) : BaseId(Between); public record BaseId([property: PII] string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("(OwnerId)\"secret-owner\"", "", "public record OwnerId([property: PII] string Raw) : EventSourceId<string>(Raw) { public static implicit operator OwnerId(string text) => new(text); }")]
    [InlineData("_owner", """readonly OwnerId _owner = "secret-owner";""", "public record OwnerId([property: PII] string Raw) : EventSourceId<string>(Raw) { public static implicit operator OwnerId(string text) => new(text); }")]
    [InlineData("_owner", """readonly ChildId _owner = "secret-owner";""", "public record ChildId(string Input) : BaseId(Input) { public static implicit operator ChildId(string text) => new(text); } public record BaseId([property: PII] string Raw) : EventSourceId<string>(Raw);")]
    public void should_withhold_a_protected_source(string source, string members, string types)
    {
        var contribution = Analyze("_ = 0", Seed.Replace("\"project\"", source, StringComparison.Ordinal), members, types);

        contribution.Facts.ShouldBeEmpty();
        BlockedLine(contribution).ShouldEqual(SecondStepLine);
        contribution.Diagnostics.Any(_ => _.ToString()!.Contains("secret-owner", StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("""new ChildId("project")""", "", "public record ChildId(string Input) : BaseId(Input); public record BaseId(string Raw) : EventSourceId<string>(Raw);")]
    [InlineData("_owner", """readonly ChildId _owner = "project";""", "public record ChildId(string Input) : BaseId(Input) { public static implicit operator ChildId(string text) => new(text); } public record BaseId(string Raw) : EventSourceId<string>(Raw);")]
    public void should_carry_an_unprotected_source_through_the_same_chain(string source, string members, string types)
    {
        var contribution = Analyze("_ = 0", Seed.Replace("\"project\"", source, StringComparison.Ordinal), members, types);

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldEqual([Text("project")]);
    }

    [Fact]
    public void should_state_no_source_for_a_fresh_identity_held_in_a_local()
    {
        const string seed = """await _scenario.Given.ForEventSource(id).Events(new ProjectRegistered("Screenplay"))""";

        var contribution = Analyze($"var id = EventSourceId.New(); {seed}", seed);

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldEqual([null, null]);
    }

    [Theory]
    [InlineData("MadeId.New()", "public record MadeId(Guid Value) : EventSourceId<Guid>(Value) { public static MadeId New() => new(Guid.NewGuid()); }")]
    [InlineData("MadeId.New()", "public record MadeId(string Value) : EventSourceId<string>(Value) { public static MadeId New() { return new(Guid.NewGuid().ToString()); } }")]
    [InlineData("_made", "public record MadeId(Guid Value) : EventSourceId<Guid>(Value) { public static MadeId New() => new(Guid.NewGuid()); }")]
    public void should_state_no_source_for_a_factory_proven_to_make_one(string source, string types)
    {
        var contribution = Analyze("_ = 0", Seed.Replace("\"project\"", source, StringComparison.Ordinal), "readonly MadeId _made = MadeId.New();", types);

        contribution.Diagnostics.ShouldBeEmpty();
        Sources(contribution).ShouldEqual([null]);
    }

    [Theory]
    [InlineData("FixedId.New()", "")]
    [InlineData("_fixedId", "readonly FixedId _fixedId = FixedId.New();")]
    [InlineData("local", "")]
    public void should_block_a_factory_returning_a_fixed_value(string source, string members)
    {
        var seed = Seed.Replace("\"project\"", source, StringComparison.Ordinal);
        var contribution = Analyze(
            "_ = 0",
            source == "local" ? $"var local = FixedId.New(); {seed}" : seed,
            members,
            """public record FixedId(string Value) : EventSourceId<string>(Value) { public static FixedId New() => new("fixed"); }""");

        contribution.Facts.ShouldBeEmpty();
        contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
    }

    [Fact]
    public void should_block_a_factory_from_a_package_outside_the_framework()
    {
        const string vendor = """
            using Cratis.Chronicle.Events;

            namespace Vendor.Identities;

            public record VendorId(string Value) : EventSourceId<string>(Value)
            {
                public static VendorId New() => new("fixed");
            }
            """;
        var package = Analyzed.Package("Vendor.Identities", vendor);
        var seed = Seed.Replace("\"project\"", "Vendor.Identities.VendorId.New()", StringComparison.Ordinal);

        var contribution = Analyze(Compile("_ = 0", seed, packages: [package]));

        contribution.Facts.ShouldBeEmpty();
        contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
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

    static int SecondStepLine => Array.FindIndex(Scenario.Split('\n'), line => line.Contains("SECOND", StringComparison.Ordinal)) + 1;

    static int BlockedLine(AdapterContribution contribution) => contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001").Source!.StartLine;

    static SpecificationEventSource Text(string value) => new() { Kind = SpecificationValueKind.Text, Scalar = value };

    static IEnumerable<SpecificationEventSource?> Sources(AdapterContribution contribution) =>
        contribution.Facts.OfType<SpecificationStepFact>()
            .Where(_ => _.Definition.Kind == SpecificationStepKind.Event)
            .OrderBy(_ => _.Definition.Key.Index)
            .Select(_ => _.Definition.EventSource);

    static Compilation Compile(string first, string second, string members = "", string types = "", IEnumerable<MetadataReference>? packages = null)
    {
        var scenario = Scenario
            .Replace("FIRST", first, StringComparison.Ordinal)
            .Replace("SECOND", second, StringComparison.Ordinal)
            .Replace("MEMBERS", members, StringComparison.Ordinal)
            .Replace("TYPES", types, StringComparison.Ordinal);

        return Analyzed.Compile(
            packages ?? [],
            ("Projects/Registration/RegisterProject/ProjectRegistered.cs", Event),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", StateView),
            (ScenarioPath, scenario),
            (IntegrationTesting.Path, IntegrationTesting.Source));
    }

    static AdapterContribution Analyze(string first, string second = "_ = 0", string members = "", string types = "")
    {
        var compilation = Compile(first, second, members, types);
        compilation.GetDiagnostics().Where(_ => _.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        return Analyze(compilation);
    }

    static AdapterContribution Analyze(Compilation compilation) =>
        new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation)]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
}
