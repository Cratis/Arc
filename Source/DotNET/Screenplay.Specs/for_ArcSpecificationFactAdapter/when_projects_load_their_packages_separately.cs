// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_projects_load_their_packages_separately
{
    [Theory]
    [InlineData("\"project\"", "\"other-project\"")]
    [InlineData("(ProjectId)\"project\"", "\"other-project\"")]
    [InlineData("\"project\"", "new ArchiveId(\"other-project\")")]
    public void should_still_prove_that_the_concept_forwards_its_value(string commandId, string eventSource)
    {
        var contribution = IdentityScenarios.Analyze(
            "[Key] ProjectId Id, ProjectLabel Label",
            "ProjectLabel Label",
            $"{IdentityScenarios.Concepts}\npublic record ArchiveId(string Value) : EventSourceId<string>(Value);",
            "ProjectRegistered Handle() => new(Label);",
            [true],
            identity: (commandId, eventSource),
            separateReferences: true);

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
    }

    [Fact]
    public void should_still_recognize_the_query_the_scenario_calls()
    {
        var application = Analyzed.Project(
            "Projects",
            [],
            ("Testing/Framework.cs", GeneratedQuerySpecificationSources.Framework),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", GeneratedQuerySpecificationSources.Application));
        var specifications = IdentityScenarios.WithSeparateReferences(Analyzed.Project(
            "Projects.Specifications",
            [application.ToMetadataReference()],
            ("Projects/Overview/ListProjects/when_project_by_id_is_queried.cs", GeneratedQuerySpecificationSources.Scenario)));

        var contribution = new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext(
            [
                SourceProjects.Create("Projects", DotNetProjectRole.Application, application),
                SourceProjects.Create("Projects.Specifications", DotNetProjectRole.Specifications, specifications)
            ]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<ArtifactFact>().Count(_ => _.Definition.Key.Kind == ArtifactKind.Query).ShouldEqual(1);
        contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
    }
}
