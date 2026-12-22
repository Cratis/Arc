// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Testing;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario;

public class when_folding_read_models_in_independent_scenarios : Specification
{
    CommandScenario<SettleStatement> _first;
    CommandScenario<SettleStatement> _second;
    CommandScenario<SettleStatement> _withoutFold;
    EventSourceId _eventSourceId;
    IMaterializedReadModels _firstMaterialized;
    IMaterializedReadModels _secondMaterialized;

    void Establish()
    {
        _eventSourceId = EventSourceId.New();
        _first = new();
        _second = new();
        _withoutFold = new();
        _first.Given.ForEventSource(_eventSourceId).Events(new LedgerCredited(7m));
        _second.Given.ForEventSource(_eventSourceId).Events(new LedgerCredited(11m));
    }

    async Task Because()
    {
        await Task.WhenAll(
            _first.Execute(new SettleStatement(_eventSourceId)),
            _second.Execute(new SettleStatement(_eventSourceId)));
        _firstMaterialized = ReadModelsOf(_first).Materialized;
        _secondMaterialized = ReadModelsOf(_second).Materialized;
    }

    void Destroy()
    {
        _first.Dispose();
        _second.Dispose();
        _withoutFold.Dispose();
    }

    [Fact] async Task should_fold_the_first_scenarios_events() =>
        await _first.ShouldHaveAppendedEvent<SettleStatement, LedgerSettled>(_eventSourceId, @event => @event.Balance == 7m);
    [Fact] async Task should_fold_the_second_scenarios_events() =>
        await _second.ShouldHaveAppendedEvent<SettleStatement, LedgerSettled>(_eventSourceId, @event => @event.Balance == 11m);
    [Fact] void should_not_share_read_models_between_scenarios() => ReferenceEquals(_firstMaterialized, _secondMaterialized).ShouldBeFalse();
    [Fact] void should_not_share_read_models_with_the_process_wide_store() => ReferenceEquals(_firstMaterialized, Defaults.Instance.EventStore.ReadModels.Materialized).ShouldBeFalse();
    [Fact] void should_not_create_a_store_before_it_is_needed() => ((ScenarioFoldStore)_withoutFold.Context[ChronicleCommandScenarioExtender.FoldStoreKey]).IsCreated.ShouldBeFalse();

    static IReadModels ReadModelsOf(CommandScenario<SettleStatement> scenario) =>
        (IReadModels)scenario.Context[ChronicleCommandScenarioExtender.ReadModelsKey];
}
