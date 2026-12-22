// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

public class and_the_guard_verdict_changes_while_a_frame_waits_to_be_written : given.a_guarded_sse_connection
{
    readonly TaskCompletionSource _releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    string? _heldQueryId;
    string _waitingQueryId = null!;
    bool _ended;

    void Establish()
    {
        _queryIds = [FirstQueryId, SecondQueryId];
        _beforeWriteCompletes = _ => HoldFirstResult(HubMessages.LastOrDefault());
        _verdict = _ => Volatile.Read(ref _ended)
            ? ObservableQueryEmissionVerdict.DenyAndTerminate
            : ObservableQueryEmissionVerdict.Allow;
    }

    async Task Because() => await RunConnection(async () =>
    {
        try
        {
            _subject.OnNext(["item-a"]);
            await WaitFor(() => _heldQueryId is not null);
            await WaitFor(() => _readModelInterceptors.ReceivedCalls().Count() == 2);
            _waitingQueryId = _heldQueryId == FirstQueryId ? SecondQueryId : FirstQueryId;
            Volatile.Write(ref _ended, true);
        }
        finally
        {
            _releaseWrite.TrySetResult();
        }

        await WaitFor(() => HasUnauthorizedFor(_waitingQueryId));
    });

    [Fact] void should_write_the_frame_that_held_the_connection() => QueryResultsFor(_heldQueryId!).Count.ShouldEqual(1);
    [Fact] void should_not_write_the_waiting_frame() => QueryResultsFor(_waitingQueryId).Count.ShouldEqual(0);
    [Fact] void should_signal_unauthorized_for_the_waiting_subscription() => HasUnauthorizedFor(_waitingQueryId).ShouldBeTrue();
    [Fact] void should_consult_the_guard_once_per_frame() => _guardCalls.Count.ShouldEqual(2);

    Task HoldFirstResult(ObservableQueryHubMessage? message)
    {
        if (_heldQueryId is not null || message is not { Type: ObservableQueryHubMessageType.QueryResult, QueryId: { } queryId })
        {
            return Task.CompletedTask;
        }

        _heldQueryId = queryId;
        _signals.Signal();
        return _releaseWrite.Task;
    }
}
