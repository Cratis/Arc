// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_an_unused_hosted_query_scenario : given.a_rendered_query_scenario
{
    void Because()
    {
        var scenario = given.RenderedQuerySources.Scenario.Replace(
            "readonly IReadModels _readModels",
            "readonly Cratis.Arc.Testing.Queries.QueryScenario<ProjectOverview> _unused = new();\n    readonly IReadModels _readModels",
            StringComparison.Ordinal);
        GenerateScenario(scenario, given.QueryOutcomeSources.QueryTestingApi);
    }

    [Fact]
    void should_emit_the_legacy_whole_result_scenario()
    {
        AssertDocument();
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeEmpty();
        var read = Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Read!;
        read.Query.ShouldEqual("ProjectById");
        read.Outcome.ShouldBeNull();
        read.Result.Select(value => value.Property).ShouldEqual(["ProjectId", "Name", "Number", "StartedOn", "UpdatedAt"]);
    }
}
