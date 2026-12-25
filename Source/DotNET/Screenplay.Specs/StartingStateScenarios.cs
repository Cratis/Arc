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
    const string Given = "await _scenario.Given.ForEventSource(\"project\").Events(new ProjectRegistered(\"Prior\"));";
    const string AppendOnceCall = $"_scenario.EventSequence.AppendOnce({Source}, {Event}, new IdempotencyKey(\"fixture-value-not-for-diagnostics\"))";
    const string AppendOnce = $"await {AppendOnceCall};";
    const string Seed = $"_scenario.Given.ForEventSource({Source}).Events({Event});";
    const string CommandSeed = "await _scenario.EventScenario.Given.ForEventSource(\"project\").Events(new ProjectRegistered(\"Prior\"));";
    const string AtRestRead = "_ = _scenario.EventScenario.ReadAppendedGenerationAtRest(EventSequenceNumber.First);";
    const string Execute = "await _scenario.Execute(new RegisterProject(\"project\", FixtureValue));";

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

    const string OwnEstablish = $"async Task Establish() {{ {CommandSeed} }}";
    const string OwnBecause = "async Task Because() => await _scenario.Execute(new RegisterProject(\"project\", \"Registered\"));";
    const string OwnSteps = $"{OwnEstablish} {OwnBecause}";
    const string SeedingBase = $$"""
        public abstract class given_a_seeded_project : Specification
        {
            protected readonly CommandScenario<RegisterProject> _scenario = new();

            protected virtual async Task Establish() { {{CommandSeed}} }
        }
        """;

    const string LifecycleBase = """
        public abstract class given_a_lifecycle : IAsyncLifetime
        {
            protected abstract Task Establish();
            protected abstract Task Because();
            public virtual async ValueTask InitializeAsync() { await Establish(); await Because(); }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
        """;

    const string EmptyStepBase = """
        public abstract class given_an_empty_step : Specification
        {
            protected readonly CommandScenario<RegisterProject> _scenario = new();

            protected virtual Task Establish() => Task.CompletedTask;
        }
        """;

    const string SilentMiddleBases = $$"""
        public abstract class given_a_lifecycle : IAsyncLifetime
        {
            protected readonly CommandScenario<RegisterProject> _scenario = new();

            protected virtual async Task Establish() { {{CommandSeed}} }
            protected abstract Task Because();
            public async ValueTask InitializeAsync() { await Establish(); await Because(); }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        public abstract class given_a_silent_middle : given_a_lifecycle
        {
            protected override Task Establish() => Task.CompletedTask;
        }
        """;

    const string OverriddenOwnSteps = $"protected override {OwnEstablish} protected override {OwnBecause}";
    const string InitializeInOrder = "await Establish(); await Because(); }";

    /// <summary>Gets the payload sentinel that diagnostic messages must not disclose.</summary>
    public const string FixtureValue = "fixture-value-not-for-diagnostics";

    /// <summary>Gets the scenario types, fixture additions, and expected call names for the read-model cases.</summary>
    public static (string Scenario, string Addition, string? Call)[] ReadModelCases =>
    [
        ("read model", $"_scenario.CollectEventsFor({Source}, [{Event}]);", "CollectEventsFor"),
        ("read model", $"await _scenario.ProcessEventsFor({Source}, [{Event}]);", "ProcessEventsFor"),
        ("read model", "await _scenario.ProcessAppendedEvents([new AppendedEvent(default!, new ProjectRegistered(\"fixture-value-not-for-diagnostics\"))]);", "ProcessAppendedEvents"),
        ("read model", $"_scenario.CollectReadModelFor({Source}, {State});", "CollectReadModelFor"),
        ("read model", $"_scenario.CollectReadModelFor({Key}, {State});", "CollectReadModelFor"),
        ("read model", $"await _scenario.Given.ForKey({Key}).ReadModel({State});", "Given.ForKey(...).ReadModel"),
        ("read model", "initial state in a field", "new ReadModelScenario<ProjectOverview>(initialState)"),
        ("read model", "initial state in a constructor", "new ReadModelScenario<ProjectOverview>(initialState)"),
        ("read model", "initial state in Establish", "new ReadModelScenario<ProjectOverview>(initialState)")
    ];

    /// <summary>Gets the scenario types, fixture additions, and expected call names for the command cases.</summary>
    public static (string Scenario, string Addition, string? Call)[] CommandCases =>
    [
        ("command", $"_scenario.AppendConcurrently({Source}, {Event});", "AppendConcurrently"),
        ("command", $"_scenario.AppendConcurrently({Source}, default(Cratis.Arc.Chronicle.Streams.EventRoute)!, {Event});", "AppendConcurrently"),
        ("command", AppendOnce, "AppendOnce"),
        ("command", $"await _scenario.EventSequence.Append<ProjectEventSource>({Source}, {Event});", "Append"),
        ("command", "await _scenario.EventSequence.CompleteStream(EventStreamType.All, EventStreamId.Default);", "CompleteStream"),
        ("command", "await _scenario.Execute(new RegisterProject(\"project\", FixtureValue));", "Execute"),
        ("command", "await new HttpClient().ExecuteCommand(\"/register\", new RegisterProject(\"project\", FixtureValue));", "ExecuteCommand"),
        ("command", "recognised seed in Because", "Events"),
        ("command", "event action in Because", "Events"),
        ("command", "command helper in Because", "Execute")
    ];

    /// <summary>Gets the scenario types, fixture additions, and expected call names for setup reached outside the direct steps.</summary>
    public static (string Scenario, string Addition, string? Call)[] IndirectCases =>
    [
        ("command", "base context", "AppendOnce"),
        ("command", "helper", "Events"),
        ("command", "extension helper", "AppendOnce"),
        ("command", "constructor", "Events"),
        ("command", "unknown method", "ConfigureNewState"),
        ("command", "base Given", "Events"),
        ("command", "base When", "Execute"),
        ("command", "write in Returns argument", "AppendOnce"),
        ("command", "write in Throws argument", "AppendOnce"),
        ("command", "helper object", "Events"),
        ("command", "helper object constructor", "Events"),
        ("command", "Because calls Establish", "Events"),
        ("command", "extra Execute in InitializeAsync", "Execute"),
        ("command", "base Because executes a command", null),
        ("command", "Establish calls a helper calling Because", "Execute"),
        ("command", "Because calls an override calling base Establish", "Events"),
        ("command", "constructor calls Establish", "Events"),
        ("command", "alias calls Establish", "Events"),
        ("command", "InitializeAsync calls Because twice", "Because"),
        ("command", "InitializeAsync calls Because before Establish", "Execute"),
        ("command", "InitializeAsync calls Establish in a branch", "Events"),
        ("command", "InitializeAsync calls Establish in a loop", "Events"),
        ("command", "InitializeAsync calls Establish in a lambda", "Events"),
        ("command", "InitializeAsync calls Establish in a conditional expression", "Events"),
        ("command", "InitializeAsync calls Establish after an early return", "Events"),
        ("command", "InitializeAsync does not await Establish", "Events"),
        ("command", "InitializeAsync calls Establish and base InitializeAsync", "Events"),
        ("command", "override seeds before base Establish", "Events"),
        ("command", "override calls base Establish twice", "Events"),
        ("command", "Establish on another instance", "Events"),
        ("command", "base InitializeAsync repeats an abstract Because", "Because"),
        ("command", "base InitializeAsync runs Because before an empty virtual Establish", "Execute"),
        ("command", "base helper calls an abstract Because", "Execute"),
        ("command", "override never calls base Establish", "base.Establish"),
        ("command", "intermediate override never calls base Establish", "base.Establish"),
        ("command", "InitializeAsync runs Establish through a delegate", "Establish"),
        ("command", "InitializeAsync passes Because as a delegate", "Because")
    ];

    /// <summary>Gets the harmless modifications that must leave the complete scenario unchanged.</summary>
    public static (string Scenario, string Addition)[] HarmlessCases =>
    [
        ("command", "_scenario.Services.AddSingleton<object>();"),
        ("command", "_scenario.Clock(DateTimeOffset.UnixEpoch);"),
        ("command", "substitute"),
        ("read model", "_scenario.WithStrictFidelity();"),
        ("command", "await _scenario.Validate(new RegisterProject(\"project\", FixtureValue));"),
        ("read model", "null initial state"),
        ("read model", "default initial state"),
        ("command", "_scenario.Describe();"),
        ("command", "uncalled helper"),
        ("command", "harmless aliases"),
        ("command", "Throws"),
        ("command", "ThrowsForAnyArgs"),
        ("command", "ThrowsAsync"),
        ("command", "ThrowsAsyncForAnyArgs"),
        ("command", "harmless helper object"),
        ("command", "InitializeAsync calls both steps"),
        ("command", "override calls base Establish"),
        ("command", "read append generation at rest"),
        ("command", "InitializeAsync calls both steps on this"),
        ("command", "InitializeAsync calls base InitializeAsync"),
        ("command", "override prepares before calling base Establish"),
        ("command", "override replaces an empty base Establish"),
        ("command", "Establish names a step")
    ];

    /// <summary>Builds the app and the scenario differing from the baseline only by the given modification.</summary>
    /// <param name="scenario">The kind of scenario to write.</param>
    /// <param name="addition">The setup call or source variation to add.</param>
    /// <returns>Sources including the test infrastructure.</returns>
    public static (string Path, string Text)[] With(string scenario, string addition = "") => scenario switch
    {
        _ when LifecycleForm(addition) is { } form =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", Overview),
            ("Projects/Registration/RegisterProject/when_registering/and_issuing_a_command.cs", LifecycleCommand(form)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ],
        "read model" =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", Overview),
            ("Projects/Overview/ListProjects/when_registering/and_reading_projects.cs", ReadModel(addition)),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ],
        "event" or "event with command target" =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Registration/RegisterProject/when_registering/and_appending_to_the_log.cs", EventScenario(addition, scenario == "event with command target")),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ],
        _ =>
        [
            ("Projects/Registration/RegisterProject/RegisterProject.cs", Registration),
            ("Projects/Overview/ListProjects/ProjectOverview.cs", Overview),
            ("Projects/Registration/RegisterProject/when_registering/and_issuing_a_command.cs", Command(addition)),
            (IntegrationTesting.Path, CommandTesting(addition))
        ]
    };

    static Lifecycle? LifecycleForm(string addition) => addition switch
    {
        "Establish calls a helper calling Because" => new(
            $"async Task Establish() {{ {CommandSeed} await Act(); }} async Task Act() => await Because(); {OwnBecause}"),
        "Because calls an override calling base Establish" => new(
            $"protected override async Task Establish() => await base.Establish(); async Task Because() {{ await Establish(); {Execute} }}",
            SeedingBase),
        "constructor calls Establish" => new($"public and_issuing_a_command() => _ = Establish(); {OwnSteps}"),
        "alias calls Establish" => new($"async Task When() => await Establish(); {OwnSteps}"),
        "InitializeAsync calls Because twice" => Xunit("await Establish(); await Because(); await Because();"),
        "InitializeAsync calls Because before Establish" => Xunit("await Because(); await Establish();"),
        "InitializeAsync calls Establish in a branch" => Xunit("if (FixtureValue.Length > 0) await Establish(); await Because();"),
        "InitializeAsync calls Establish in a loop" => Xunit("for (var i = 0; i < 2; i++) await Establish(); await Because();"),
        "InitializeAsync calls Establish in a lambda" => Xunit("Func<Task> twice = async () => await Establish(); await twice(); await twice();"),
        "InitializeAsync calls Establish in a conditional expression" => Xunit("await (FixtureValue.Length > 0 ? Establish() : Task.CompletedTask); await Because();"),
        "InitializeAsync calls Establish after an early return" => Xunit("if (FixtureValue.Length > 0) return; await Establish(); await Because();"),
        "InitializeAsync does not await Establish" => Xunit("var establishing = Establish(); await Because(); await establishing;"),
        "InitializeAsync calls Establish and base InitializeAsync" => new(
            $"public new async ValueTask InitializeAsync() {{ await Establish(); await base.InitializeAsync(); }} {OwnSteps}",
            Bases: "Specification, IAsyncLifetime"),
        "override seeds before base Establish" => new(
            $"protected override async Task Establish() {{ {CommandSeed} await base.Establish(); }} {OwnBecause}",
            SeedingBase),
        "override calls base Establish twice" => new(
            $"protected override async Task Establish() {{ await base.Establish(); await base.Establish(); }} {OwnBecause}",
            SeedingBase),
        "Establish on another instance" => new(
            $"async Task Establish() {{ {CommandSeed} await new given_a_seeded_project().Establish(); }} {OwnBecause}",
            SeedingBase.Replace("abstract class", "class", StringComparison.Ordinal).Replace("protected virtual", "public virtual", StringComparison.Ordinal),
            "given_a_seeded_project"),
        "InitializeAsync calls both steps on this" => Xunit("await this.Establish(); await this.Because().ConfigureAwait(false);"),
        "InitializeAsync calls base InitializeAsync" => new(
            $"public override async ValueTask InitializeAsync() => await base.InitializeAsync(); protected override {OwnEstablish} protected override {OwnBecause}",
            LifecycleBase,
            "given_a_lifecycle"),
        "override prepares before calling base Establish" => new(
            $"protected override async Task Establish() {{ _scenario.Describe(); await base.Establish(); }} {OwnBecause}",
            SeedingBase),
        "base InitializeAsync repeats an abstract Because" => new(
            OverriddenOwnSteps,
            LifecycleBase.Replace(InitializeInOrder, "await Establish(); await Because(); await Because(); }", StringComparison.Ordinal),
            "given_a_lifecycle"),
        "base InitializeAsync runs Because before an empty virtual Establish" => new(
            OverriddenOwnSteps,
            LifecycleBase
                .Replace("protected abstract Task Establish();", "protected virtual Task Establish() => Task.CompletedTask;", StringComparison.Ordinal)
                .Replace(InitializeInOrder, "await Because(); await Establish(); }", StringComparison.Ordinal),
            "given_a_lifecycle"),
        "base helper calls an abstract Because" => new(
            OverriddenOwnSteps,
            LifecycleBase.Replace(InitializeInOrder, "await Establish(); await Because(); await Act(); } Task Act() => Because();", StringComparison.Ordinal),
            "given_a_lifecycle"),
        "override never calls base Establish" => new($"protected override {OwnEstablish} {OwnBecause}", SeedingBase),
        "intermediate override never calls base Establish" => new(
            $"protected override async Task Establish() => await base.Establish(); protected override {OwnBecause}",
            SilentMiddleBases,
            "given_a_silent_middle"),
        "InitializeAsync runs Establish through a delegate" => Xunit("Func<Task> step = Establish; await step(); await step(); await Because();"),
        "InitializeAsync passes Because as a delegate" => Xunit("await Establish(); await Task.Run(this.Because);"),
        "override replaces an empty base Establish" => new($"protected override {OwnEstablish} {OwnBecause}", EmptyStepBase, "given_an_empty_step"),
        "Establish names a step" => new($"async Task Establish() {{ _ = nameof(Because); {CommandSeed} }} {OwnBecause}"),
        _ => null
    };

    static Lifecycle Xunit(string initialization) => new(
        $"public async ValueTask InitializeAsync() {{ {initialization} }} public ValueTask DisposeAsync() => ValueTask.CompletedTask; {OwnSteps}",
        Bases: "IAsyncLifetime");

    static string LifecycleCommand(Lifecycle form) => $$"""
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Cratis.Specifications;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_registering;

        {{form.Context}}

        public class and_issuing_a_command : {{form.Bases}}
        {
            const string FixtureValue = "{{FixtureValue}}";
            {{(form.Context.Contains("_scenario", StringComparison.Ordinal) ? string.Empty : "readonly CommandScenario<RegisterProject> _scenario = new();")}}

            {{form.Members}}

            [Fact] public Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>("project", e => e.Name == "Registered");
        }

        public static class ProjectSetup
        {
            public static void Describe(this CommandScenario<RegisterProject> scenario) { }
        }
        """;

    static string CommandTesting(string addition) => addition switch
    {
        "unknown method" => AddCommandMember("public void ConfigureNewState(string value) { }"),
        "_scenario.Services.AddSingleton<object>();" => AddCommandMember(
            "public Microsoft.Extensions.DependencyInjection.IServiceCollection Services { get; } = new Microsoft.Extensions.DependencyInjection.ServiceCollection();"),
        "_scenario.Clock(DateTimeOffset.UnixEpoch);" => IntegrationTesting.Source + """

            namespace Cratis.Arc.Testing.Commands
            {
                public static class CommandScenarioGeneratedValueExtensions
                {
                    extension<TCommand>(CommandScenario<TCommand> scenario)
                    {
                        public CommandScenario<TCommand> Clock(System.DateTimeOffset instant) => scenario;
                    }
                }
            }
            """,
        _ => IntegrationTesting.Source
    };

    static string AddCommandMember(string member) => IntegrationTesting.Source.Replace(
        "public Task<CommandResult> Execute", $"{member}\npublic Task<CommandResult> Execute", StringComparison.Ordinal);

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
        var plainXunit = addition == "InitializeAsync calls both steps" || addition == "extra Execute in InitializeAsync";
        var overridesEstablish = addition == "override calls base Establish";
        var overridesBecause = addition == "base Because executes a command";
        var usesBaseScenario = overridesEstablish || overridesBecause;
        var (establish, extraMember) = addition switch
        {
            "helper" => ("SeedProject();", $"void SeedProject() => {Seed}"),
            "extension helper" => ("await _scenario.SeedProject();", string.Empty),
            "constructor" => (string.Empty, $"public and_issuing_a_command() => _scenario.Given.ForEventSource({Source}).Events({Event});"),
            "unknown method" => ("_scenario.ConfigureNewState(FixtureValue);", string.Empty),
            "substitute" => ($$"""
                var sequence = Substitute.For<IEventSequence>();
                sequence.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue)).Returns(default(AppendResult)!);
                sequence.Received().AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue));
                sequence.When(_ => _.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue))).Do(_ => { });
                """, string.Empty),
            "command helper in Because" => (string.Empty, $"async Task ExecuteFirst() {{ {Execute} }}"),
            "write in Returns argument" => ($"Substitute.For<Func<AppendResult>>()().Returns(await {AppendOnceCall});", string.Empty),
            "write in Throws argument" => ($"Substitute.For<Func<object>>()().Throws(new InvalidOperationException((await {AppendOnceCall}).ToString()));", string.Empty),
            "Throws" or "ThrowsForAnyArgs" or "ThrowsAsync" or "ThrowsAsyncForAnyArgs" => (SubstituteThrows(addition), string.Empty),
            "helper object" or "harmless helper object" => ("new ProjectSeeder(_scenario).Seed();", string.Empty),
            "helper object constructor" => ("_ = new ProjectSeeder(_scenario);", string.Empty),
            "InitializeAsync calls both steps" or "extra Execute in InitializeAsync" => (string.Empty, XunitLifecycle(addition)),
            "uncalled helper" => (string.Empty, $"async Task NeverCalled() {{ {AppendOnce} }}"),
            _ => (addition.EndsWith(';') ? addition : string.Empty, string.Empty)
        };
        var lifecycle = BaseLifecycle(addition);
        var baseClass = plainXunit ? "IAsyncLifetime" : lifecycle.Length > 0 ? "given_a_project" : "Specification";
        var baseFieldAccess = usesBaseScenario ? "protected " : string.Empty;
        var baseContext = lifecycle.Length > 0 ? $$"""
            public {{(usesBaseScenario ? "abstract " : string.Empty)}}class given_a_project : Specification
            {
                const string FixtureValue = "{{FixtureValue}}";
                {{baseFieldAccess}}readonly CommandScenario<RegisterProject> _scenario = new();

                {{lifecycle}}
            }
            """ : string.Empty;
        var extension = addition == "extension helper" ? $$"""
            public static Task SeedProject(this CommandScenario<RegisterProject> scenario) =>
                scenario.EventSequence.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey("fixture-value-not-for-diagnostics"));
            """ : string.Empty;
        var because = addition switch
        {
            "recognised seed in Because" => Seed,
            "event action in Because" => $"await _scenario.EventScenario.When.ForEventSource(\"project\").Events({Event});",
            "command helper in Because" => "await ExecuteFirst();",
            "Because calls Establish" => "await Establish();",
            "base Because executes a command" => "await base.Because();",
            "read append generation at rest" => AtRestRead,
            _ => string.Empty
        };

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
            using NSubstitute.ExceptionExtensions;
            using Projects.Projects.Overview.ListProjects;
            using Projects.Projects.Registration.RegisterProject;
            using Xunit;

            namespace Projects.Projects.Registration.RegisterProject.when_registering;

            {{baseContext}}

            public class and_issuing_a_command : {{baseClass}}
            {
                const string FixtureValue = "{{FixtureValue}}";
                {{(usesBaseScenario ? string.Empty : "readonly CommandScenario<RegisterProject> _scenario = new();")}}
                {{extraMember}}

                {{(overridesEstablish ? "protected override " : string.Empty)}}async Task Establish()
                {
                    {{(overridesEstablish ? "await base.Establish();" : CommandSeed)}}
                    {{establish}}
                }

                {{(overridesBecause ? "protected override " : string.Empty)}}async Task Because()
                {
                    {{because}}
                    await _scenario.Execute(new RegisterProject("project", "Registered"));
                }

                [Fact] {{(plainXunit ? "public " : string.Empty)}}Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>("project", e => e.Name == "Registered");
            }

            {{Seeder(addition)}}

            public class ProjectEventSource : Cratis.Chronicle.EventSources.IEventSource;

            public static class ProjectSetup
            {
                public static void Describe(this CommandScenario<RegisterProject> scenario) { }
                {{extension}}
            }
            """;
    }

    static string XunitLifecycle(string addition) => $$"""
        public async ValueTask InitializeAsync()
        {
            await Establish();
            {{(addition == "extra Execute in InitializeAsync" ? Execute : string.Empty)}}
            await Because();
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        """;

    static string BaseLifecycle(string addition) => addition switch
    {
        "base context" => $"async Task Establish() => {AppendOnce}",
        "override calls base Establish" => $"protected virtual async Task Establish() => {CommandSeed}",
        "base Because executes a command" => $"protected virtual async Task Because() => {Execute}",
        "base Given" => $"void Given() => {Seed}",
        "base When" => $"async Task When() => {Execute}",
        "harmless aliases" => """
            void Given() => _scenario.Describe();

            async Task When() => await _scenario.Validate(new RegisterProject("project", FixtureValue));
            """,
        _ => string.Empty
    };

    static string SubstituteThrows(string method) => $$"""
        var sequence = Substitute.For<IEventSequence>();
        sequence.AppendOnce({{Source}}, {{Event}}, new IdempotencyKey(FixtureValue)).{{method}}(new InvalidOperationException());
        """;

    static string Seeder(string addition) => addition switch
    {
        "helper object" or "harmless helper object" => $$"""
            public class ProjectSeeder(CommandScenario<RegisterProject> _scenario)
            {
                public void Seed() => Prepare();

                void Prepare() => {{(addition == "helper object" ? Seed : "_scenario.Describe();")}}
            }
            """,
        "helper object constructor" => $$"""
            public class ProjectSeeder
            {
                public ProjectSeeder(CommandScenario<RegisterProject> _scenario) => {{Seed}}
            }
            """,
        _ => string.Empty
    };

    static string EventScenario(string addition, bool withCommandTarget) => $$"""
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.EventSequences;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_registering;

        public class and_appending_to_the_log
        {
            readonly EventScenario _scenario = new();
            {{(withCommandTarget ? "readonly CommandScenario<RegisterProject> _command = new();" : string.Empty)}}
            readonly EventSourceId _id = new("project");

            async Task Establish()
            {
                {{(withCommandTarget ? string.Empty : "await _scenario.Given.ForEventSource(_id).Events(new ProjectRegistered(\"Prior\"));")}}
                {{EventSetup(addition)}}
            }

            async Task Because() => await _scenario.When.ForEventSource(_id).Events(new ProjectRegistered("Registered"));

            [Fact] Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>(_id, e => e.Name == "Registered");
        }
        """;

    static string EventSetup(string addition) => addition switch
    {
        "AppendOnce" => AppendOnce,
        "arrange through When" => $"await _scenario.When.ForEventSource(_id).Events({Event});",
        _ => string.Empty
    };

    sealed record Lifecycle(string Members, string Context = "", string Bases = "Specification")
    {
        public string Bases { get; } = Context.Length > 0 && Bases == "Specification" ? "given_a_seeded_project" : Bases;
    }
}
