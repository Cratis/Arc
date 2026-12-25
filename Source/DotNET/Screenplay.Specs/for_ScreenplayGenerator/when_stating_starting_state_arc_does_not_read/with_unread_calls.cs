// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

/// <summary>Checks each source variation against the document and its diagnostics.</summary>
public class with_unread_calls : Specification
{
    const string EarlyExecutionBeforeCaller = "early Execute before caller registration on an open command";

    (string Case, string? Call, string? Location, string[] Errors, ScreenplayGenerationResult Result)[] _cases;

    static IEnumerable<(string Name, string? Call, string? Location, (string Path, string Text)[] Sources)> Cases =>
        StartingStateScenarios.ReadModelCases.Concat(StartingStateScenarios.CommandCases).Concat(StartingStateScenarios.IndirectCases)
            .Select(_ => (_.Addition, _.Call, LocationOf(_.Addition), StartingStateScenarios.With(_.Scenario, _.Addition)))
            .Concat([
                ("event: AppendOnce", "AppendOnce", null, StartingStateScenarios.With("event", "AppendOnce")),
                ("event: arrange through When", "Events", null, StartingStateScenarios.With("event", "arrange through When")),
                (EarlyExecutionBeforeCaller, "Execute", null, OpenCommandWithEarlyExecution())
            ])
            .Concat(ReactorStartingState.Cases);

    void Because() => _cases = Cases.Select(input =>
    {
        var (errors, result) = Generate(input.Sources);
        return (input.Name, input.Call, input.Location, errors, result);
    }).ToArray();

    [Fact] void should_bind_each_fixture() => _cases.SelectMany(_ => _.Errors.Select(error => $"{_.Case}: {error}")).ShouldBeEmpty();

    [Fact] void should_omit_each_scenario() => _cases.Where(_ => _.Result.Model.Slices.Any(slice => slice.Specifications.Any())).Select(_ => _.Case).ShouldBeEmpty();

    [Fact]
    void should_report_one_unreadable_scenario_warning() => _cases
        .Where(_ => !_.Result.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity))
            .SequenceEqual([(ScreenplayDiagnosticCodes.UnreadableSpecification, ScreenplayDiagnosticSeverity.Warning)]))
        .Select(_ => _.Case).ShouldBeEmpty();

    [Fact]
    void should_name_the_unread_call() => _cases
        .Where(_ => _.Call is { } call && !_.Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains($"'{call}'", StringComparison.Ordinal)))
        .Select(_ => _.Case).ShouldBeEmpty();

    [Fact]
    void should_identify_where_the_call_is_written_when_needed() => _cases
        .Where(_ => _.Location is { } location && !_.Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(location, StringComparison.Ordinal)))
        .Select(_ => _.Case).ShouldBeEmpty();

    [Fact]
    void should_not_disclose_any_fixture_value() => _cases
        .Where(_ => _.Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(StartingStateScenarios.FixtureValue, StringComparison.Ordinal)))
        .Select(_ => _.Case).ShouldBeEmpty();

    [Fact]
    void should_name_early_execution_before_the_caller_initialization_reason()
    {
        var message = _cases.Single(_ => _.Case == EarlyExecutionBeforeCaller).Result.Diagnostics.Single().Message;
        var action = message.IndexOf("'Execute'", StringComparison.Ordinal);
        var initialization = message.IndexOf("initialized before the caller is registered", StringComparison.Ordinal);
        (action >= 0 && initialization > action).ShouldBeTrue();
    }

    static (string Path, string Text)[] OpenCommandWithEarlyExecution() => CallerScenarioSources.With(
        $"_scenario.Execute(new RegisterAuthor(\"author\", \"Prior\")); {CallerScenarioSources.Setup(CallerScenarioSources.RolePrincipal)}",
        authorization: string.Empty);

    static string? LocationOf(string addition) => addition switch
    {
        "helper" => "SeedProject",
        "constructor" or "helper object constructor" => "a constructor",
        "base Given" => "Given",
        "base When" => "When",
        "Because calls Establish" => "Because calls 'Establish'",
        "override never calls base Establish" => "given_a_seeded_project",
        "intermediate override never calls base Establish" => "given_a_lifecycle",
        _ => null
    };

    /// <summary>Generates the document and collects source binding errors for the test.</summary>
    /// <param name="sources">The application and specification source.</param>
    /// <returns>The binding errors and the generation result.</returns>
    internal static (string[] Errors, ScreenplayGenerationResult Result) Generate((string Path, string Text)[] sources)
    {
        var compilation = Analyzed.Compile(sources);
        return (Analyzed.ErrorsIn(compilation).ToArray(), new ScreenplayGenerator().Generate(compilation, new ScreenplayOptions()));
    }
}
