// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_identity_evidence_cannot_be_proven
{
    [Theory]
    [InlineData("string Id, string Label", IdentityScenarios.ReturnsEvent, false)]
    [InlineData("[Key] string Id, [Key] string Label", IdentityScenarios.ReturnsEvent, false)]
    [InlineData("[Key] string? Id, string Label", IdentityScenarios.ReturnsEvent, false)]
    [InlineData(IdentityScenarios.StringInputs, "void Handle() { }", true)]
    [InlineData(IdentityScenarios.StringInputs, "(ProjectRegistered, EventSourceId) Handle() => (new(Id, Label), Id);", true)]
    public void should_leave_out_the_scenario_without_guessing_its_identity(string inputs, string handler, bool hasIdentifier)
    {
        var contribution = IdentityScenarios.Analyze(false, inputs, handler, true);
        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
        contribution.Facts.OfType<ArtifactMemberRoleFact>().Any().ShouldEqual(hasIdentifier);
        contribution.Facts.OfType<RelationshipFact>().Any(fact => fact.Definition.Key.Kind == RelationshipKind.Produces).ShouldBeFalse();

        var graph = new GenerationResolver().Resolve([contribution]);
        graph.Specifications.ShouldBeEmpty();
        graph.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(GenerationDiagnosticCodes.UnsupportedSpecificationEventSource);
    }
}
