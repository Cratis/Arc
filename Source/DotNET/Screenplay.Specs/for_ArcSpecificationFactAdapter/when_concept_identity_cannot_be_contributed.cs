// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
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
    [InlineData(false)]
    [InlineData(true)]
    public void should_not_contribute_a_generic_concept_instantiated_with_two_backings(bool containingTypeIsGeneric)
    {
        const string nested = """
            public static class GenericScope<T> where T : System.IComparable
            {
                public record GenericValue(T Value) : ConceptAs<T>(Value);
            }
            """;
        const string direct = "public record GenericValue<T>(T Value) : ConceptAs<T>(Value) where T : System.IComparable;";
        var text = containingTypeIsGeneric ? "GenericScope<string>.GenericValue?" : "GenericValue<string>?";
        var number = containingTypeIsGeneric ? "GenericScope<int>.GenericValue?" : "GenericValue<int>?";
        var contribution = IdentityScenarios.Analyze(
            $"{IdentityScenarios.StringInputs}, {text} Text = null, {number} Number = null",
            "string Id, string Label",
            containingTypeIsGeneric ? nested : direct,
            IdentityScenarios.ReturnsEvent,
            [true]);

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<ArtifactMemberRoleFact>().Count().ShouldEqual(1);
        contribution.Facts.OfType<ConceptRepresentationFact>().ShouldBeEmpty();
        contribution.Facts.OfType<ArtifactFact>().Where(fact => fact.Definition.Key.Kind == ArtifactKind.Concept).ShouldBeEmpty();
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
