// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ClientEnumerableObservable.when_handling_connection;

public class and_guard_denies_an_emission : given.a_guarded_client_enumerable_observable
{
    [Theory]
    [InlineData(ObservableQueryEmissionVerdict.DenyAndTerminate)]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable)]
    async Task should_withhold_data_and_terminate_the_stream(ObservableQueryEmissionVerdict verdict)
    {
        _verdict = _ => verdict;
        await RunConnection();

        _sent.Count(_ => _.IsAuthorized).ShouldEqual(0);
        _sent.Count(_ => !_.IsAuthorized).ShouldEqual(1);
        _guardCalls.Count.ShouldEqual(1);
    }
}
