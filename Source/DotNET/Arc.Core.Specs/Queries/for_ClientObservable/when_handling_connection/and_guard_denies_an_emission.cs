// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ClientObservable.when_handling_connection;

public class and_guard_denies_an_emission : given.a_guarded_client_observable
{
    [Theory]
    [InlineData(ObservableQueryEmissionVerdict.DenyAndTerminate)]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable)]
    async Task should_withhold_data_and_terminate_the_stream(ObservableQueryEmissionVerdict verdict)
    {
        _verdict = _ => verdict;
        await RunConnection(async () =>
        {
            _subject.OnNext("event-store-a");
            await WaitFor(() => ServerEndedTheConnection);

            _subject.OnNext("event-store-b");
            await Task.Delay(50);
        });

        _sent.Count(_ => _.IsAuthorized).ShouldEqual(0);
        _sent.Count(_ => !_.IsAuthorized).ShouldEqual(1);
        ServerEndedTheConnection.ShouldBeTrue();
        _guardCalls.Count.ShouldEqual(1);
    }
}
