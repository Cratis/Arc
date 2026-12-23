// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay;

/// <summary>Provides the same authored scenarios for both specification output surfaces.</summary>
internal static class StartingStateScenarios
{
    const string Event = "new ProjectRegistered(\"fixture-value-not-for-diagnostics\")";
    const string State = "new ProjectOverview { Name = \"fixture-value-not-for-diagnostics\" }";
    const string Key = "new Dictionary<string, object> { [\"Number\"] = 42 }";
    const string Source = "EventSourceId.New()";
    const string Given = "await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered(\"Prior\"));";
    const string AppendOnce = $"await _scenario.EventSequence.AppendOnce({Source}, {Event}, new IdempotencyKey(\"fixture-value-not-for-diagnostics\"));";

    const string Registration = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;

        namespace Projects.Projects.Registration.RegisterProject;

        [EventType] public record ProjectRegistered(string Name);

        [Command]
        public record RegisterProject([Key] string Id, string Name)
        {
            public ProjectRegistered Handle() => new(Name);
        }
        """;

    const string Overview = """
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

    /// <summary>Gets the payload sentinel that diagnostic messages must not disclose.</summary>
    public const string FixtureValue = "fixture-value-not-for-diagnostics";

    /// <summary>Gets the scenario types, fixture additions, and expected call names for the read-model cases.</summary>
    public static TheoryData<string, string, string> ReadModelCases => new()
    {
        { "read model", $"_scenario.CollectEventsFor({Source}, [{Event}]);", "CollectEventsFor" },
        { "read model", $"await _scenario.ProcessEventsFor({Source}, [{Event}]);", "ProcessEventsFor" },
        { "read model", "await _scenario.ProcessAppendedEvents([new AppendedEvent(default!, new ProjectRegistered(\"fixture-value-not-for-diagnostics\"))]);", "ProcessAppendedEvents" },
        { "read model", $"_scenario.CollectReadModelFor({Source}, {State});", "CollectReadModelFor" },
        { "read model", $"_scenario.CollectReadModelFor({Key}, {State});", "CollectReadModelFor" },
        { "read model", $"await _scenario.Given.ForKey({Key}).ReadModel({State});", "Given.ForKey(...).ReadModel" },
        { "read model", "initial state in a field", "new ReadModelScenario<ProjectOverview>(initialState)" },
        { "read model", "initial state in a constructor", "new ReadModelScenario<ProjectOverview>(initialState)" },
        { "read model", "initial state in Establish", "new ReadModelScenario<ProjectOverview>(initialState)" }
    };

    /// <summary>Gets the scenario types, fixture additions, and expected call names for the command cases.</summary>
    public static TheoryData<string, string, string> CommandCases => new()
    {
        { "command", $"_scenario.AppendConcurrently({Source}, {Event});", "AppendConcurrently" },
        { "command", $"_scenario.AppendConcurrently({Source}, default(Cratis.Arc.Chronicle.Streams.EventRoute)!, {Event});", "AppendConcurrently" },
        { "command", AppendOnce, "AppendOnce" },
        { "command", $"await _scenario.EventSequence.Append<ProjectEventSource>({Source}, {Event});", "Append" },
        { "command", "await _scenario.EventSequence.CompleteStream(EventStreamType.All, EventStreamId.Default);", "CompleteStream" },
        { "command", "await _scenario.Execute(new RegisterProject(\"project\", FixtureValue));", "Execute" },
        { "command", "await new HttpClient().ExecuteCommand(\"/register\", new RegisterProject(\"project\", FixtureValue));", "ExecuteCommand" },
        { "command", "recognised seed in Because", "Events" }
    };

    /// <summary>Gets the scenario types, fixture additions, and expected call names for setup reached outside the direct steps.</summary>
    public static TheoryData<string, string, string> IndirectCases => new()
    {
        { "command", "base context", "AppendOnce" },
        { "command", "helper", "Events" },
        { "command", "extension helper", "AppendOnce" },
        { "command", "constructor", "Events" },
        { "command", "unknown method", "ConfigureNewState" }
    };

    /// <summary>Gets the harmless modifications that must leave the complete scenario unchanged.</summary>
    public static TheoryData<string, string> HarmlessCases => new()
    {
        { "command", "_scenario.Services.AddSingleton<object>();" },
        { "command", "_scenario.Clock(DateTimeOffset.UnixEpoch);" },
        { "command", "substitute" },
        { "read model", "_scenario.WithStrictFidelity();" },
        { "command", "await _scenario.Validate(new RegisterProject(\"project\", FixtureValue));" },
        { "read model", "null initial state" },
        { "read model", "default initial state" },
        { "command", "_scenario.Describe();" },
        { "command", "uncalled helper" }
    };

    /// <summary>Builds the app and the scenario differing from the baseline only by the given modification.</summary>
    /// <param name="scenario">The kind of scenario to write.</param>
    /// <param name="addition">The setup call or source variation to add.</param>
    /// <returns>Sources including the test infrastructure.</returns>
    public static (string Path, string Text)[] With(string scenario, string addition = "") => scenario switch
    {
        "read model" =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", Overview),
            ("Projects/Overview/ListProjects/when_registering/and_reading_projects.cs", ReadModel(addition)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ],
        "event" =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Registration/RegisterProject/when_registering/and_appending_to_the_log.cs", EventScenario(addition)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ],
        _ =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", Overview),
            ("Projects/Registration/RegisterProject/when_registering/and_issuing_a_command.cs", Command(addition)),
            (IntegrationTesting.Path, addition == "unknown method"
                ? IntegrationTesting.Source.Replace("public Task<CommandResult> Execute", "public void ConfigureNewState(string value) { }\npublic Task<CommandResult> Execute", StringComparison.Ordinal)
                : IntegrationTesting.Source)
        ]
    };

    static string ReadModel(string addition)
    {
        var initializer = addition switch
        {
            "initial state in a field" => $" = new(initialState: {State})",
            "initial state in a constructor" => string.Empty,
            "null initial state" => " = new(null)",
            "default initial state" => " = new(default)",
            _ => " = new()"
        };
        var constructor = addition == "initial state in a constructor"
            ? $"public and_reading_projects() => _scenario = new ReadModelScenario<ProjectOverview>({State});"
            : string.Empty;
        var establish = addition == "initial state in Establish"
            ? $"_ = new ReadModelScenario<ProjectOverview>(initialState: {State});"
            : addition.EndsWith(';') ? addition : string.Empty;

        return $$"""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Testing.ReadModels;
            using Cratis.Specifications;
            using Projects.Projects.Overview.ListProjects;
            using Projects.Projects.Registration.RegisterProject;
            using Xunit;

            namespace Projects.Projects.Overview.ListProjects.when_registering;

            public class and_reading_projects : Specification
            {
                readonly ReadModelScenario<ProjectOverview> _scenario{{initializer}};
                {{constructor}}

                async Task Establish()
                {
                    {{Given}}
                    {{establish}}
                }

                [Fact] void should_project_name() => _scenario.Instance!.Name.ShouldEqual("Prior");
            }
            """;
    }

    static string Command(string addition)
    {
        var (establish, extraMember) = addition switch
        {
            "helper" => ("SeedProject();", $"void SeedProject() => _scenario.Given.ForEventSource({Source}).Events({Event});"),
            "extension helper" => ("await _scenario.SeedProject();", string.Empty),
            "constructor" => (string.Empty, $"public and_issuing_a_command() => _scenario.Given.ForEventSource({Source}).Events({Event});"),
            "unknown method" => ("_scenario.ConfigureNewState(FixtureValue);", string.Empty),
            "substitute" => ($$"""
                var sequence = Substitute.For<IEventSequence>();
                sequence.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue)).Returns(default(AppendResult)!);
                sequence.Received().AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue));
                sequence.When(_ => _.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue))).Do(_ => { });
                """, string.Empty),
            "uncalled helper" => (string.Empty, $"async Task NeverCalled() {{ {AppendOnce} }}"),
            _ => (addition.EndsWith(';') ? addition : string.Empty, string.Empty)
        };
        var baseClass = addition == "base context" ? "given_a_project" : "Specification";
        var baseContext = addition == "base context" ? $$"""
            public class given_a_project : Specification
            {
                readonly CommandScenario<RegisterProject> _baseScenario = new();

                async Task Establish() => {{AppendOnce.Replace("_scenario", "_baseScenario", StringComparison.Ordinal)}}
            }
            """ : string.Empty;
        var extension = addition == "extension helper" ? $$"""
            public static Task SeedProject(this CommandScenario<RegisterProject> scenario) =>
                scenario.EventSequence.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey("fixture-value-not-for-diagnostics"));
            """ : string.Empty;
        var because = addition == "recognised seed in Because"
            ? $"_scenario.Given.ForEventSource({Source}).Events({Event});"
            : string.Empty;

        return $$"""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;
            using Cratis.Arc.Chronicle.Testing.Commands;
            using Cratis.Arc.Testing.Commands;
            using Cratis.Chronicle.EventSequences;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Testing.EventSequences;
            using Cratis.Chronicle.Testing.ReadModels;
            using Cratis.Chronicle.XUnit.Integration;
            using Cratis.Specifications;
            using Microsoft.Extensions.DependencyInjection;
            using NSubstitute;
            using Projects.Projects.Overview.ListProjects;
            using Projects.Projects.Registration.RegisterProject;
            using Xunit;

            namespace Projects.Projects.Registration.RegisterProject.when_registering;

            {{baseContext}}

            public class and_issuing_a_command : {{baseClass}}
            {
                const string FixtureValue = "{{FixtureValue}}";
                readonly CommandScenario<RegisterProject> _scenario = new();
                readonly EventSourceId _id = EventSourceId.New();
                {{extraMember}}

                async Task Establish()
                {
                    await _scenario.EventScenario.Given.ForEventSource(_id).Events(new ProjectRegistered("Prior"));
                    {{establish}}
                }

                async Task Because()
                {
                    {{because}}
                    await _scenario.Execute(new RegisterProject("project", "Registered"));
                }

                [Fact] Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>("project", e => e.Name == "Registered");
            }

            public class ProjectEventSource : Cratis.Chronicle.EventSources.IEventSource;

            public static class ProjectSetup
            {
                public static void Describe(this CommandScenario<RegisterProject> scenario) { }
                {{extension}}
            }
            """;
    }

    static string EventScenario(string addition) => $$"""
        using System.Threading.Tasks;
        using Cratis.Chronicle.EventSequences;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_registering;

        public class and_appending_to_the_log
        {
            readonly EventScenario _scenario = new();
            readonly EventSourceId _id = EventSourceId.New();

            async Task Establish()
            {
                await _scenario.Given.ForEventSource(_id).Events(new ProjectRegistered("Prior"));
                {{(addition == "AppendOnce" ? AppendOnce : $"await _scenario.When.ForEventSource(_id).Events({Event});")}}
            }

            async Task Because() => await _scenario.When.ForEventSource(_id).Events(new ProjectRegistered("Registered"));

            [Fact] Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>(_id, e => e.Name == "Registered");
        }
        """;
}
