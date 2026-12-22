// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario;

public class when_reading_models_after_the_scenario_is_disposed : Specification
{
    IReadModels _readModels;
    ScenarioFoldStore _foldStore;
    Exception? _failure;

    void Establish()
    {
        var scenario = new CommandScenario<SettleStatement>();
        _readModels = (IReadModels)scenario.Context[ChronicleCommandScenarioExtender.ReadModelsKey];
        _foldStore = (ScenarioFoldStore)scenario.Context[ChronicleCommandScenarioExtender.FoldStoreKey];
        scenario.Dispose();
    }

    void Because() => _failure = Catch.Exception(() => _ = _readModels.Materialized);

    [Fact] void should_refuse() => _failure.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_create_a_store_that_nothing_disposes() => _foldStore.IsCreated.ShouldBeFalse();
}
