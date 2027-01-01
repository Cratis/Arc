// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_websocket_connection;

public class and_unsubscribe_arrives_during_a_send : given.a_guarded_websocket_connection
{
    readonly TaskCompletionSource _sendStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseSend = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _registeredCount;

    void Establish()
    {
        _queryIds = [FirstQueryId, SecondQueryId];
        _queryIdToUnsubscribe = FirstQueryId;
        _healthTracker.When(_ => _.RegisterSubscription(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<QuerySubscriptionMetadata>()))
            .Do(_ =>
            {
                Interlocked.Increment(ref _registeredCount);
                _signals.Signal();
            });
        _webSocket.Send(Arg.Any<ArraySegment<byte>>(), Arg.Any<System.Net.WebSockets.WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => Send(callInfo.Arg<ArraySegment<byte>>(), callInfo.Arg<CancellationToken>()));
    }

    async Task Because()
    {
        try
        {
            await RunConnection(
                async () =>
                {
                    await WaitFor(() => _registeredCount == 2);
                    _subject.OnNext(["first"]);
                    await _sendStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
                },
                async () =>
                {
                    _releaseSend.TrySetResult();
                    await WaitFor(() => CountQueryResultsFor(SecondQueryId) == 1);
                    _subject.OnNext(["after-unsubscribe"]);
                    await WaitFor(() => CountQueryResultsFor(SecondQueryId) == 2);
                }).WaitAsync(TimeSpan.FromSeconds(20));
        }
        finally
        {
            _releaseSend.TrySetResult();
        }
    }

    [Fact] void should_finish_the_frame_that_already_started() => CountQueryResultsFor(FirstQueryId).ShouldEqual(1);
    [Fact] void should_keep_streaming_the_other_query() => CountQueryResultsFor(SecondQueryId).ShouldEqual(2);
    [Fact] void should_not_report_the_subscription_as_unauthorized() => HasUnauthorizedFor(FirstQueryId).ShouldBeFalse();
    [Fact] void should_not_send_a_late_error() => HasErrorFor(FirstQueryId).ShouldBeFalse();
    [Fact] void should_not_track_data_as_served_for_the_ended_subscription() => _healthTracker.DidNotReceive().RecordDataServed(Arg.Any<string>(), FirstQueryId);
    [Fact] void should_unregister_the_unsubscribed_query_once() => _healthTracker.Received(1).UnregisterSubscription(Arg.Any<string>(), FirstQueryId);

    async Task Send(ArraySegment<byte> data, CancellationToken token)
    {
        var message = JsonSerializer.Deserialize<ObservableQueryHubMessage>(data.AsSpan(), _arcOptions.Value.JsonSerializerOptions);
        if (message?.Type == ObservableQueryHubMessageType.QueryResult && string.Equals(message.QueryId, FirstQueryId, StringComparison.Ordinal))
        {
            _sendStarted.TrySetResult();
            await _releaseSend.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
        }

        if (message is not null)
        {
            _sentMessages.Enqueue(message);
            _signals.Signal();
        }
    }
}
