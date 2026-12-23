// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class with_harmless_calls : Specification
{
    (string Name, string[] Errors, ScreenplayGenerationResult Baseline, ScreenplayGenerationResult Changed)[] _cases;
    ScreenplayGenerationResult _event;
    string[] _eventErrors;

    void Because()
    {
        _cases = StartingStateScenarios.HarmlessCases.Select(input =>
        {
            var (baselineErrors, baseline) = with_unread_calls.Generate(StartingStateScenarios.With(input.Scenario));
            var (changedErrors, changed) = with_unread_calls.Generate(StartingStateScenarios.With(input.Scenario, input.Addition));
            return (input.Addition, baselineErrors.Concat(changedErrors).ToArray(), baseline, changed);
        }).ToArray();
        (_eventErrors, _event) = with_unread_calls.Generate(StartingStateScenarios.With("event"));
    }

    [Fact] void should_bind_each_fixture() => _cases.SelectMany(_ => _.Errors).Concat(_eventErrors).ShouldBeEmpty();

    [Fact]
    void should_keep_each_scenario_and_its_document() => _cases
        .Where(_ => _.Baseline.Model.Slices.SelectMany(slice => slice.Specifications).Count() != 1 || _.Changed.Source != _.Baseline.Source)
        .Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_add_no_warnings_for_harmless_calls() => _cases
        .Where(_ => !_.Changed.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message))
            .SequenceEqual(_.Baseline.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message))))
        .Select(_ => $"{_.Name}: {string.Join("; ", _.Changed.Diagnostics.Select(diagnostic => diagnostic.Message))}").ShouldBeEmpty();

    [Fact]
    void should_keep_the_seed_and_command_when_steps_are_called_explicitly() => _cases
        .Where(_ => _.Name == "InitializeAsync calls both steps" || _.Name == "override calls base Establish")
        .SelectMany(_ => _.Changed.Model.Slices.SelectMany(slice => slice.Specifications))
        .Select(_ => (Seed: string.Join(',', _.Given.Select(state => state.Name)), Action: _.When?.Name))
        .ShouldEqual([("ProjectRegistered", "RegisterProject"), ("ProjectRegistered", "RegisterProject")]);

    [Fact]
    void should_keep_the_event_appended_as_the_action() =>
        _event.Model.Slices.SelectMany(_ => _.Specifications).Select(_ => _.When!.Name).ShouldEqual(["ProjectRegistered"]);
}
