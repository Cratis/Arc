// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Testing.for_QueryScenario.when_observing;

public class and_an_emission_guard_denies : given.an_observable_query
{
    [Theory]
    [InlineData(ObservableQueryEmissionVerdict.DenyAndTerminate)]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable)]
    async Task should_withhold_data_and_end_the_observation(ObservableQueryEmissionVerdict verdict)
    {
        var guards = Substitute.For<IObservableQueryEmissionGuards>();
        guards.HasGuards.Returns(true);
        guards.Guard(Arg.Any<ObservableQueryEmissionContext>()).Returns(ObservableQueryEmissionVerdict.Allow, verdict);
        _scenario.Services.AddSingleton(guards);

        var observation = await _scenario.Observe(nameof(ObservableScenarioReadModel.Current), cancellationToken: TestContext.Current.CancellationToken);
        _state.Subject.OnNext(new("Guarded"));
        var result = await observation.Next(cancellationToken: TestContext.Current.CancellationToken);

        result.IsAuthorized.ShouldBeFalse();
        result.Data.ShouldBeNull();
        ((BehaviorSubject<ObservableScenarioReadModel>)_state.Subject).HasObservers.ShouldBeFalse();
    }
}
