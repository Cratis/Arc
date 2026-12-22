// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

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
}
