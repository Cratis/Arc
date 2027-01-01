// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_unsubscribe;

public class and_a_frame_is_in_flight : given.a_guarded_sse_connection
{
    readonly TaskCompletionSource _writeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _queryIds = [FirstQueryId, SecondQueryId];
        _connectionContext.Write(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => Write(callInfo.Arg<string>(), callInfo.Arg<CancellationToken>()));
    }

    Task Because() => RunConnection(async () =>
    {
        _subject.OnNext(["first"]);
        try
        {
            await _writeStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await Unsubscribe(FirstQueryId).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            _releaseWrite.TrySetResult();
        }

        await WaitFor(() => CountQueryResultsFor(SecondQueryId) == 1);
        _subject.OnNext(["after-unsubscribe"]);
        await WaitFor(() => CountQueryResultsFor(SecondQueryId) == 2);
    });

    [Fact] void should_finish_the_frame_that_already_started() => CountQueryResultsFor(FirstQueryId).ShouldEqual(1);
    [Fact] void should_keep_streaming_the_other_query() => CountQueryResultsFor(SecondQueryId).ShouldEqual(2);
    [Fact] void should_not_report_the_subscription_as_unauthorized() => HasUnauthorizedFor(FirstQueryId).ShouldBeFalse();
    [Fact] void should_not_send_a_late_error() => HasErrorFor(FirstQueryId).ShouldBeFalse();
    [Fact] void should_not_track_data_as_served_for_the_ended_subscription() => _healthTracker.DidNotReceive().RecordDataServed(Arg.Any<string>(), FirstQueryId);
    [Fact] void should_unregister_the_unsubscribed_query_once() => _healthTracker.Received(1).UnregisterSubscription(Arg.Any<string>(), FirstQueryId);

    async Task Write(string frame, CancellationToken token)
    {
        var message = JsonSerializer.Deserialize<ObservableQueryHubMessage>(frame["data: ".Length..], _arcOptions.Value.JsonSerializerOptions);
        if (message?.Type == ObservableQueryHubMessageType.QueryResult && string.Equals(message.QueryId, FirstQueryId, StringComparison.Ordinal))
        {
            _writeStarted.TrySetResult();
            await _releaseWrite.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
        }

        _messages.Enqueue(frame);
        _signals.Signal();
    }
}
