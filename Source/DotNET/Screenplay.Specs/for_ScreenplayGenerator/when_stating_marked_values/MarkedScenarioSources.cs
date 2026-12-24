// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

internal static class MarkedScenarioSources
{
    internal const string Pii = "Cratis.Chronicle.Compliance.GDPR.PII";
    internal const string Encrypted = "Cratis.Chronicle.ProtectedValues.Encrypted";
    internal const string NotAudited = "Cratis.Arc.Chronicle.Commands.NotAudited";
    internal const string Text = "invented-fixture-data";
    internal const string Uuid = "f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e";
    internal const string UppercaseUuid = "F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E";
    internal const string Parse = $"Guid.Parse(\"{UppercaseUuid}\")";
    internal const string Name = "WhenRegisteringAndTheEventMatches";
    internal const string QueryName = "WhenProjectByIdIsQueried";
    internal const string EventAssertion = "_scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>(\"project\", @event => @event.Value == VALUE)";

    internal static (string Path, string Text)[] Command(
        string type,
        string value,
        string commandMark = "",
        string eventMark = "",
        string declarations = "",
        string? assertion = null,
        string? given = null,
        string action = "new RegisterProject(\"project\", VALUE)",
        string? scenario = null)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Keys;
            using Cratis.Concepts;

            namespace Library.Projects.Registration;

            {{declarations}}

            [EventType]
            public record ProjectRegistered({{Mark(eventMark)}}{{type}} Value);

            [Command]
            public record RegisterProject([property: Key] string Id, {{Mark(commandMark)}}{{type}} Value)
            {
                public ProjectRegistered Handle() => new(Value);
            }
            """;
        var test = $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Cratis.Arc.Chronicle.Testing.Commands;
            using Cratis.Arc.Testing.Commands;
            using Cratis.Chronicle.Testing.EventSequences;
            using Cratis.Specifications;
            using Xunit;

            namespace Library.Projects.Registration.when_registering;

            {{scenario ?? "public class and_the_event_matches"}}
            {
                readonly CommandScenario<RegisterProject> _scenario = new();
                Result _result = null!;

                {{given}}
                async Task Because() => _result = await _scenario.Execute({{action}});

                {{(assertion is null ? "[Fact] void should_reject() => _result.ShouldHaveValidationErrors();" : $"[Fact] Task should_append() => {assertion};")}}
            }
            """;
        return
        [
            ("Library/Projects/Registration/Registration.cs", source),
            ("Library/Projects/Registration/when_registering/and_the_event_matches.cs", test.Replace("VALUE", value, StringComparison.Ordinal)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ];
    }

    internal static (string Path, string Text)[] Query(string property) => RenderedQuerySources.Sources(RenderedQuerySources.Scenario)
        .Select(file => (file.Path, file.Text.Replace(property, Mark(Pii) + property, StringComparison.Ordinal))).ToArray();

    internal static (string Path, string Text)[] ReadModelSource()
    {
        const string Event = """
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;

            namespace Projects.Projects.Registration.RegisterProject;

            [EventType]
            public record ProjectRegistered(string Name);

            [Command]
            public record RegisterProject(string Name)
            {
                public ProjectRegistered Handle() => new(Name);
            }
            """;

        const string StateView = """
            using Cratis.Arc.Queries.ModelBound;
            using Cratis.Chronicle.Projections.ModelBound;
            using Projects.Projects.Registration.RegisterProject;

            namespace Projects.Projects.Overview.ListProjects;

            [ReadModel]
            [FromEvent<ProjectRegistered>]
            public record ProjectOverview
            {
                public string Name { get; init; } = string.Empty;
            }
            """;

        const string Scenario = """
            using System;
            using System.Threading.Tasks;
            using Cratis.Chronicle.Compliance.GDPR;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Testing.ReadModels;
            using Cratis.Specifications;
            using Projects.Projects.Overview.ListProjects;
            using Projects.Projects.Registration.RegisterProject;
            using Xunit;

            namespace Projects.Projects.Overview.ListProjects.when_a_project_was_registered;

            public class when_a_project_was_registered : Specification
            {
                readonly EventSourceId _projectId = EventSourceId.New();
                readonly ReadModelScenario<ProjectOverview> _scenario = new();

                ReadModelSourceGivenBuilder<ProjectOverview> Held => _scenario.Given.ForEventSource("project");

                static EventSourceId NextId() => EventSourceId.New();


                async Task Establish()
                {
                    await _scenario.Given.ForEventSource(new OwnerId(Guid.Parse("f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e"))).Events(new ProjectRegistered("Screenplay"));
                }

                [Fact] void should_project_name() => _scenario.Instance!.Name.ShouldEqual("Screenplay");
            }

            public record OwnerId([property: PII] Guid Raw) : EventSourceId<Guid>(Raw);
            """;
        return
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Event),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", StateView),
            ("Projects/Overview/ListProjects/when_a_project_was_registered.cs", Scenario),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ];
    }

    internal static string Mark(string mark) => mark.Length == 0 ? string.Empty : $"[property: {mark}] ";
}
