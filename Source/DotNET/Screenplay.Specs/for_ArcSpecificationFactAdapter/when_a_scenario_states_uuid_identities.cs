// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_states_uuid_identities
{
    const string CommandId = "f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e";
    const string EventSource = "0b6f2d4a-93c1-4f7e-a5d8-1c2e3f4a5b6c";
    const string Concept = "public record ProjectId(System.Guid Value) : EventSourceId<System.Guid>(Value);";

    static AdapterContribution Analyze(string identifierType, string declarations, string commandId) =>
        IdentityScenarios.Analyze(
            $"[Key] {identifierType} Id, string Label",
            "string Label",
            declarations,
            "ProjectRegistered Handle() => new(Label);",
            [true],
            identity: (commandId, $"System.Guid.Parse(\"{EventSource}\")"));

    [Theory]
    [InlineData("System.Guid", "", $"System.Guid.Parse(\"{CommandId}\")", "id Uuid identifier")]
    [InlineData("ProjectId", Concept, $"new ProjectId(System.Guid.Parse(\"{CommandId}\"))", "id ProjectId identifier")]
    public void should_bind_the_literal_event_source(string identifierType, string declarations, string commandId, string identifier)
    {
        var contribution = Analyze(identifierType, declarations, commandId);
        contribution.Diagnostics.ShouldBeEmpty();
        var graph = new GenerationResolver().Resolve([contribution]);
        graph.Diagnostics.ShouldBeEmpty();
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");
        lowering.Diagnostics.ShouldBeEmpty();

        var scenario = lowering.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        ((LiteralExpressionSyntax)scenario.ThenEvents.Single().For!).Value.ShouldEqual(EventSource);
        ((LiteralExpressionSyntax)scenario.When!.Values.Single(value => value.Property == "id").Source).Value.ShouldEqual(CommandId);

        var source = new ScreenplayPrinter().Print(lowering.Application);
        source.ShouldContain($"for \"{EventSource}\"");
        source.ShouldContain(identifier);
        if (declarations.Length > 0)
        {
            source.ShouldContain("concept ProjectId : Uuid");
        }
    }

    [Fact]
    public void should_leave_out_a_computed_identity()
    {
        var contribution = Analyze("System.Guid", string.Empty, "System.Guid.NewGuid()");
        contribution.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("ARCSP0001");
        contribution.Facts.OfType<SpecificationScenarioFact>().ShouldBeEmpty();
    }

    [Fact]
    public void should_leave_out_a_protected_identity()
    {
        var contribution = Analyze("ProjectId", $"[PII] {Concept}", $"new ProjectId(System.Guid.Parse(\"{CommandId}\"))");
        contribution.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("ARCSP0001");
        contribution.Diagnostics.ShouldEachConformTo(diagnostic => !diagnostic.Message.Contains(CommandId, StringComparison.OrdinalIgnoreCase));
        contribution.Facts.ShouldBeEmpty();
    }

    [Fact]
    public void should_state_the_event_uuid_in_neutral_facts()
    {
        var contribution = AnalyzeEvent("System.Guid", string.Empty, "== System.Guid.Parse(\"F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E\")");
        contribution.Diagnostics.ShouldBeEmpty();
        var graph = new GenerationResolver().Resolve([contribution]);
        graph.Diagnostics.ShouldBeEmpty();
        var lowering = new ScreenplayLowerer().Lower(graph, "Projects");

        // The handler builds the event from 'default!', so no property of the production is proven.
        lowering.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual(["GEN0109"]);
        var scenario = lowering.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        ((LiteralExpressionSyntax)scenario.ThenEvents.Single().Values.Single(value => value.Property == "id").Source).Value.ShouldEqual(CommandId);
    }

    [Theory]
    [InlineData("System.Guid", "", $"!= System.Guid.Parse(\"{CommandId}\")")]
    [InlineData("ProjectId", $"[PII] {Concept}", $"== new ProjectId(System.Guid.Parse(\"{CommandId}\"))")]
    public void should_not_contribute_a_scenario_with_an_unreadable_predicate(string type, string declarations, string comparison)
    {
        var contribution = AnalyzeEvent(type, declarations, comparison);
        contribution.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("ARCSP0001");
        contribution.Facts.OfType<SpecificationScenarioFact>().ShouldBeEmpty();
        contribution.Diagnostics.ShouldEachConformTo(diagnostic => !diagnostic.Message.Contains(CommandId, StringComparison.OrdinalIgnoreCase));
    }

    static AdapterContribution AnalyzeEvent(string type, string declarations, string comparison) =>
        IdentityScenarios.Analyze(
            IdentityScenarios.StringInputs,
            $"{type} Id",
            declarations,
            "ProjectRegistered Handle() => new(default!);",
            [true],
            identity: ("\"project\"", "\"other-project\""),
            predicate: $"@event.Id {comparison}");
}
