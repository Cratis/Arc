// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Cratis.Screenplay.Printing;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_concept_identity_cannot_be_contributed
{
    const string ConceptInputs = "ProjectId Id, ProjectLabel Label";
    const string IdHeader = "public record ProjectId(string Value) : ConceptAs<string>(Value)";

    [Theory]
    [InlineData("PII", false)]
    [InlineData("Encrypted", false)]
    [InlineData("NotAudited", false)]
    [InlineData("PII", true)]
    [InlineData("Encrypted", true)]
    [InlineData("NotAudited", true)]
    public void should_withhold_a_concept_marked_on_its_type_or_base(string marking, bool onBase)
    {
        var header = onBase
            ? $"[{marking}] public abstract record ProtectedId(string Value) : ConceptAs<string>(Value);\npublic record ProjectId(string Value) : ProtectedId(Value)"
            : $"[{marking}] {IdHeader}";
        var declarations = IdentityScenarios.Concepts.Replace(IdHeader, header, StringComparison.Ordinal);
        AssertProtected(IdentityScenarios.Analyze($"[Key] {ConceptInputs}", ConceptInputs, declarations, IdentityScenarios.ReturnsEvent, [true]));
    }

    [Theory]
    [InlineData("PII")]
    [InlineData("Encrypted")]
    [InlineData("property: NotAudited")]
    public void should_withhold_a_concept_marked_on_a_positional_member(string marking) =>
        AssertProtected(IdentityScenarios.Analyze(
            $"[Key] [{marking}] {ConceptInputs}", ConceptInputs, IdentityScenarios.Concepts, IdentityScenarios.ReturnsEvent, [true]));

    [Theory]
    [InlineData("PII", false)]
    [InlineData("Encrypted", false)]
    [InlineData("NotAudited", false)]
    [InlineData("PII", true)]
    [InlineData("Encrypted", true)]
    [InlineData("NotAudited", true)]
    public void should_withhold_a_concept_marked_only_in_an_unrelated_nested_type(string marking, bool separateProject)
    {
        var unrelated = $$"""
            using Cratis.Arc.Chronicle.Commands;
            using Cratis.Chronicle.Compliance.GDPR;
            using Cratis.Chronicle.ProtectedValues;
            using Projects.Projects.Registration.RegisterProject;

            namespace Projects.Archives;

            public static class Storage
            {
                public record ArchivedList([{{marking}}] ProjectId?[]? Ids);
            }
            """;
        AssertProtected(IdentityScenarios.Analyze(
            $"[Key] {ConceptInputs}", ConceptInputs, IdentityScenarios.Concepts, IdentityScenarios.ReturnsEvent, [true], (unrelated, separateProject)));
    }

    [Theory]
    [InlineData("public abstract record Archived<T>([PII] T Id); public record ArchivedProject(ProjectId Id) : Archived<ProjectId>(Id);")]
    [InlineData("public record ArchivedProjects([PII] Dictionary<string, ProjectId> Ids);")]
    public void should_withhold_a_concept_marked_through_a_generic_type(string declarations)
    {
        var unrelated = $$"""
            using System.Collections.Generic;
            using Cratis.Chronicle.Compliance.GDPR;
            using Projects.Projects.Registration.RegisterProject;

            namespace Projects.Archives;

            {{declarations}}
            """;
        AssertProtected(IdentityScenarios.Analyze(
            $"[Key] {ConceptInputs}", ConceptInputs, IdentityScenarios.Concepts, IdentityScenarios.ReturnsEvent, [true], (unrelated, false)));
    }

    [Theory]
    [InlineData("public record Value<T>(T Content) : ConceptAs<T>(Content) where T : System.IComparable;", "Value<string>", "Value<int>")]
    [InlineData(
        "public static class Scope<T> where T : System.IComparable { public record Value(T Content) : ConceptAs<T>(Content); }",
        "Scope<string>.Value",
        "Scope<int>.Value")]
    public void should_not_contribute_a_generic_concept(string declaration, string text, string number)
    {
        const string name = "Projects";
        var source = $$"""
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Keys;
            using Cratis.Concepts;

            namespace Projects.Registration;

            {{declaration}}

            [Command]
            public record RegisterProject([Key] string Id, {{text}} Text, {{number}} Number)
            {
                public void Handle() { }
            }
            """;
        var compilation = Analyzed.Project(name, [], ("Projects/Registration/RegisterProject.cs", source));
        var project = SourceProjects.Create(name, DotNetProjectRole.Application, compilation);
        var context = new DotNetAnalysisContext([project]);
        var command = compilation.GetTypeByMetadataName("Projects.Registration.RegisterProject")!;
        var key = new ArtifactKey { Subject = context.SubjectForType(command)!, Kind = ArtifactKind.Command };
        var evidence = new ArcSpecificationEvidence(context, project, new AdapterIdentity { Id = "test.identity", Version = "1.0.0" }, []);

        var facts = new ArcSpecificationIdentityFacts(context, new SemanticModels([compilation])).Read(command, key, [], evidence);

        facts.Single().ShouldBeOfExactType<ArtifactMemberRoleFact>();
    }

    static void AssertProtected(AdapterContribution contribution)
    {
        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
        var concept = contribution.Facts.OfType<ArtifactFact>().Single(fact => fact.Definition.Key.Kind == ArtifactKind.Concept);
        concept.Definition.Name.ShouldEqual("ProjectLabel");
        contribution.Facts.OfType<ConceptRepresentationFact>().Single().Subject.ShouldEqual(concept.Subject);

        var graph = new GenerationResolver().Resolve([contribution]);
        var application = new ScreenplayLowerer().Lower(graph, "Projects").Application;
        application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices)
            .SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        new ScreenplayPrinter().Print(application).ShouldNotContain("concept ProjectId");
    }
}
