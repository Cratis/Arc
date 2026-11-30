// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_a_subscriber_is_slower_than_the_producer;

public class and_the_terminal_error_cannot_be_written : given.a_guarded_websocket_connection
{
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _connectionWasCancelled;

    void Establish()
    {
        _arcOptions.Value.Query.MaxQueuedEmissionsPerSubscription = 1;
        _beforeSendCompletes = message => message.Type switch
        {
            ObservableQueryHubMessageType.QueryResult => _release.Task,
            ObservableQueryHubMessageType.Error => Task.FromException(new IOException()),
            _ => Task.CompletedTask
        };
    }

    async Task Because() => await RunConnection(async () =>
    {
        await WaitFor(() => _subject.HasObservers);
        _subject.OnNext(["first"]);
        await WaitFor(() => CountQueryResultsFor(FirstQueryId) == 1);
        _subject.OnNext(["overflow"]);
        _release.SetResult();

        using var observed = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, _receiveToken).WaitAsync(observed.Token);
        }
        catch (OperationCanceledException)
        {
            _connectionWasCancelled = _receiveToken.IsCancellationRequested;
        }
    });

    [Fact] void should_disconnect_the_client() => _connectionWasCancelled.ShouldBeTrue();
}
