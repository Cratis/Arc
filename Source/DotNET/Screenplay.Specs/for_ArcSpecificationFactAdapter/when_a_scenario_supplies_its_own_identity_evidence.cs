// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_supplies_its_own_identity_evidence
{
    [Theory]
    [InlineData(false, "String")]
    [InlineData(true, "ProjectId")]
    public void should_lower_the_scenario_from_arc_facts_alone(bool concepts, string identifierType)
    {
        var contribution = IdentityScenarios.Analyze(concepts, IdentityScenarios.StringInputs, IdentityScenarios.ReturnsEvent, true);
        contribution.Diagnostics.ShouldBeEmpty();
        var graph = new GenerationResolver().Resolve([contribution]);
        graph.Diagnostics.ShouldBeEmpty();
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        lowering.Diagnostics.ShouldBeEmpty();

        var scenario = lowering.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        var appended = scenario.ThenEvents.Single();
        ((LiteralExpressionSyntax)appended.For!).Value.ShouldEqual("other-project");
        scenario.When!.Values.OrderBy(value => value.Property, StringComparer.Ordinal)
            .Select(value => ((LiteralExpressionSyntax)value.Source).Value).ShouldEqual(["project", "Screenplay"]);
        appended.Values.OrderBy(value => value.Property, StringComparer.Ordinal)
            .Select(value => ((LiteralExpressionSyntax)value.Source).Value).ShouldEqual(["project", "Screenplay"]);

        var source = new ScreenplayPrinter().Print(lowering.Application);
        source.ShouldContain($"id {identifierType} identifier");
        source.ShouldContain("produces ProjectRegistered");
        if (concepts)
        {
            source.ShouldContain("concept ProjectId : String");
            source.ShouldContain("concept ProjectLabel : String");
        }
    }
}
