// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Printing;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_identity_evidence_is_shared
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_merge_corroborating_facts_in_either_adapter_order(bool includeCommand)
    {
        var contribution = IdentityScenarios.Analyze(true, IdentityScenarios.StringInputs, IdentityScenarios.ReturnsEvent, true);
        contribution.Diagnostics.ShouldBeEmpty();
        var command = contribution.Facts.OfType<ArtifactFact>().Single(fact => fact.Definition.Key.Kind == ArtifactKind.Command);
        command.Definition.Properties.Any(property => property.IsIdentifier).ShouldBeFalse();
        var adapter = new AdapterIdentity { Id = "test.identity", Version = "1.0.0" };
        var corroboration = new AdapterContribution
        {
            Adapter = adapter,
            Facts = [.. contribution.Facts
                .Where(fact => includeCommand ? fact.Id == command.Id : IdentityScenarios.IsIdentityFact(fact))
                .Select(fact => fact with
                {
                    Id = new() { Value = $"{adapter.Id}:{fact.Id.Value}" },
                    Evidence = fact.Evidence with { Adapter = adapter }
                })]
        };

        var forward = Lower([contribution, corroboration], expectedScenarios: 1);
        var reverse = Lower([corroboration, contribution], expectedScenarios: 1);
        reverse.ShouldEqual(forward);
        forward.ShouldContain("id ProjectId identifier");
        forward.ShouldContain("produces ProjectRegistered");
    }

    [Fact]
    public void should_retain_the_same_evidence_in_either_project_order()
    {
        var forward = IdentityScenarios.Analyze(true, IdentityScenarios.StringInputs, IdentityScenarios.ReturnsEvent, true, false);
        var reverse = IdentityScenarios.Analyze(true, IdentityScenarios.StringInputs, IdentityScenarios.ReturnsEvent, false, true);

        forward.Diagnostics.ShouldBeEmpty();
        reverse.Diagnostics.ShouldBeEmpty();
        var orderedForward = forward.Facts.OrderBy(fact => fact.Id.Value, StringComparer.Ordinal);
        var orderedReverse = reverse.Facts.OrderBy(fact => fact.Id.Value, StringComparer.Ordinal);
        orderedReverse.Select(fact => (fact.Id, fact.Evidence)).ShouldEqual(orderedForward.Select(fact => (fact.Id, fact.Evidence)));
        Lower([reverse], expectedScenarios: 2).ShouldEqual(Lower([forward], expectedScenarios: 2));
    }

    static string Lower(IReadOnlyList<AdapterContribution> contributions, int expectedScenarios)
    {
        var graph = new GenerationResolver().Resolve(contributions);
        graph.Diagnostics.ShouldBeEmpty();
        graph.Specifications.Count.ShouldEqual(expectedScenarios);
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        lowering.Diagnostics.ShouldBeEmpty();
        return new ScreenplayPrinter().Print(lowering.Application);
    }
}
