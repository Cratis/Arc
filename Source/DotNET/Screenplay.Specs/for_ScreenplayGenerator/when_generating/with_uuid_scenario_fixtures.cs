// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class with_uuid_scenario_fixtures
{
    const string Uuid = "f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e";
    const string Parsed = $"Guid.Parse(\"{Uuid}\")";
    const string GuidId = "public Guid Id { get; init; }";
    const string ProjectIdId = "public ProjectId Id { get; init; } = null!;";
    const string AuthorKey = "[Cratis.Chronicle.Keys.Key] public string Key { get; init; } = string.Empty;";
    const string Concept = "public record ProjectId(Guid Value) : Cratis.Concepts.ConceptAs<Guid>(Value);";

    static (string Path, string Text)[] Sources(string properties, string value, string declarations = "", string given = "") =>
    [
        ("Library/Authors/Registration/Registration.cs", $$"""
            #nullable enable
            using System;
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Arc.Queries.ModelBound;
            using Cratis.Chronicle.Events;

            namespace Library.Authors.Registration;

            [EventType]
            public record AuthorRegistered(string Name);

            [Command]
            public record RegisterAuthor
            {
                public string Name { get; init; } = string.Empty;
                {{properties}}
                public AuthorRegistered Handle() => new(Name);
            }

            {{declarations}}
            """),
        ("Library/Authors/Registration/when_registering/and_the_fixture_states_a_uuid.cs", $$"""
            using System;
            using System.Threading.Tasks;
            using Cratis.Arc.Testing.Commands;
            using Cratis.Arc.Chronicle.Testing.Commands;
            using Cratis.Chronicle.Testing.EventSequences;
            using Library.Authors.Registration;
            using Xunit;

            namespace Library.Authors.Registration.when_registering;

            public class and_the_fixture_states_a_uuid
            {
                readonly CommandScenario<RegisterAuthor> _scenario = new();
                Result _result = null!;

                void Establish() { {{given}} }
                async Task Because() => _result = await _scenario.Execute(new RegisterAuthor { Name = "Mary Shelley"{{value}} });

                [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
            }
            """),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ];

    static ScreenplayGenerationResult Generate((string Path, string Text)[] sources)
    {
        Analyzed.ErrorsIn(sources).ShouldBeEmpty();

        return new ScreenplayGenerator().Generate(Analyzed.Compile(sources), new ScreenplayOptions());
    }

    static void AssertStated(ScreenplayGenerationResult result, string value)
    {
        result.Source.ShouldContain("specification WhenRegisteringAndTheFixtureStatesAUuid");
        result.Source.ShouldContain(value);
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain(ScreenplayDiagnosticCodes.UnreadableSpecification);
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain(ScreenplayDiagnosticCodes.DocumentDidNotBind);
    }

    static void AssertOmitted(ScreenplayGenerationResult result)
    {
        result.Source.ShouldNotContain("specification WhenRegisteringAndTheFixtureStatesAUuid");
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(ScreenplayDiagnosticCodes.UnreadableSpecification);
    }

    [Theory]
    [InlineData(GuidId, "Guid.Parse(\"F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E\")", "")]
    [InlineData(GuidId, "new Guid(\"f5a0c7ef2e5f4c4d8d2562b477b75f4e\")", "")]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", Concept)]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", "public record ProjectId(Guid Value) : EventSourceId<Guid>(Value);")]
    [InlineData(ProjectIdId, Parsed, "public record ProjectId(Guid Value) : Cratis.Concepts.ConceptAs<Guid>(Value) { public static implicit operator ProjectId(Guid value) => new(value); }")]
    public void should_state_the_canonical_uuid(string property, string expression, string declarations) =>
        AssertStated(Generate(Sources(property, $", Id = {expression}", declarations)), $"id = \"{Uuid}\"");

    [Fact]
    public void should_state_a_uuid_in_a_given_event() =>
        AssertStated(
            Generate(Sources(
                AuthorKey,
                ", Key = \"author\"",
                "[EventType] public record ProjectLinked(Guid ProjectId);",
                $"_scenario.Given.ForEventSource(\"author\").Events(new ProjectLinked({Parsed}));")),
            $"projectId = \"{Uuid}\"");

    [Fact]
    public void should_state_a_uuid_in_a_read_model_fixture() =>
        AssertStated(
            Generate(Sources(
                AuthorKey,
                ", Key = \"author\"",
                "[ReadModel] public record ProjectView([Cratis.Chronicle.Keys.Key] string Id, Guid ProjectId) { public static ProjectView? ById(string id) => null; }",
                $"_scenario.Given.ForEventSource(\"author\").ReadModel(new ProjectView(\"author\", {Parsed}));")),
            $"projectId = \"{Uuid}\"");

    [Theory]
    [InlineData(GuidId, "Guid.Parse(\"not-a-uuid\")", "")]
    [InlineData(ProjectIdId, "new ProjectId(Guid.NewGuid())", Concept)]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", "public record ProjectId : Cratis.Concepts.ConceptAs<Guid> { public ProjectId(Guid value) : base(value == Guid.Empty ? Guid.NewGuid() : value) { } }")]
    [InlineData(GuidId, "default(Guid)", "")]
    public void should_omit_the_scenario(string property, string expression, string declarations) =>
        AssertOmitted(Generate(Sources(property, $", Id = {expression}", declarations)));

    [Theory]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", $"[Cratis.Chronicle.Compliance.GDPR.PII] {Concept}")]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", $"[Cratis.Chronicle.ProtectedValues.Encrypted] {Concept}")]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", $"[Cratis.Arc.Chronicle.Commands.NotAudited] {Concept}")]
    [InlineData($"[Cratis.Chronicle.Compliance.GDPR.PII] {GuidId}", Parsed, "")]
    [InlineData(ProjectIdId, $"new ProjectId({Parsed})", $"{Concept} public class Person {{ [Cratis.Chronicle.Compliance.GDPR.PII] public ProjectId? Project {{ get; init; }} }}")]
    public void should_never_state_a_protected_uuid(string property, string expression, string declarations)
    {
        var result = Generate(Sources(property, $", Id = {expression}", declarations));
        AssertOmitted(result);
        result.Source.Contains(Uuid, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        result.Diagnostics.ShouldEachConformTo(diagnostic => !diagnostic.Message.Contains(Uuid, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void should_keep_uuid_text_in_a_string_property_as_written() =>
        AssertStated(
            Generate(Sources("public string Id { get; init; } = string.Empty;", ", Id = \"F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E\"")),
            "id = \"F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E\"");
}
