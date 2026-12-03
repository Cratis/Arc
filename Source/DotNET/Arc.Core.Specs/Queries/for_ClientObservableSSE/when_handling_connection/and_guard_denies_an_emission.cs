// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ClientObservableSSE.when_handling_connection;

public class and_guard_denies_an_emission : given.a_guarded_client_observable_sse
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
            await WaitFor(() => _messages.Count == 1);

            _subject.OnNext("event-store-b");
            await Task.Delay(50);
        });

        WrittenResults.Count(_ => _.IsAuthorized).ShouldEqual(0);
        WrittenResults.Count(_ => !_.IsAuthorized).ShouldEqual(1);
        _guardCalls.Count.ShouldEqual(1);
    }
}
