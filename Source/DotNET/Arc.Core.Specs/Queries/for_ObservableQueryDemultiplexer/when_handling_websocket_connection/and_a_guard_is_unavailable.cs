// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_websocket_connection;

public class and_a_guard_is_unavailable : given.a_guarded_websocket_connection
{
    [Theory]
    [InlineData(true, 42L, ObservableQueryEmissionVerdict.Unavailable, ObservableQueryHubMessageType.Unavailable)]
    [InlineData(true, null, ObservableQueryEmissionVerdict.Unavailable, ObservableQueryHubMessageType.Unauthorized)]
    [InlineData(false, 42L, ObservableQueryEmissionVerdict.Unavailable, ObservableQueryHubMessageType.Unauthorized)]
    [InlineData(true, 42L, ObservableQueryEmissionVerdict.DenyAndTerminate, ObservableQueryHubMessageType.Unauthorized)]
    async Task should_withhold_the_snapshot_and_use_the_negotiated_terminal_frame(
        bool optIn, long? revision, ObservableQueryEmissionVerdict verdict, ObservableQueryHubMessageType expected)
    {
        _context.Query.Returns(new Dictionary<string, string> { ["supportsUnavailable"] = optIn ? "true" : "false" });
        _streamingData = new[] { "guarded" };
        _subscriptionRevisions = [revision];
        _verdict = _ => verdict;

        await RunConnection(() => Task.CompletedTask);

        _sentMessages.Single(_ => _.Type == ObservableQueryHubMessageType.Connected).SupportsUnavailable.ShouldEqual(optIn);
        var terminal = _sentMessages.Single(_ => _.QueryId == FirstQueryId);
        terminal.Type.ShouldEqual(expected);
        terminal.Revision.ShouldEqual(revision);
        (terminal.Payload is null or System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Null }).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_end_replay_or_enumeration_without_delivering_any_data(bool replay)
    {
        using var replayed = new BehaviorSubject<IEnumerable<string>>(["guarded"]);
        _streamingData = replay ? replayed : ABatchEvery10Milliseconds(TestContext.Current.CancellationToken);
        _context.Query.Returns(new Dictionary<string, string> { ["supportsUnavailable"] = "true" });
        _subscriptionRevisions = [42];
        _verdict = _ => ObservableQueryEmissionVerdict.Unavailable;

        await RunConnection(async () =>
        {
            await WaitFor(() => _sentMessages.Any(_ => _.Type == ObservableQueryHubMessageType.Unavailable));
            if (!replay) await WaitFor(() => Volatile.Read(ref _unregisteredCount) == 1);
            replayed.HasObservers.ShouldBeFalse();
        });

        _sentMessages.Single(_ => _.QueryId == FirstQueryId).Revision.ShouldEqual(42L);
        CountQueryResultsFor(FirstQueryId).ShouldEqual(0);
        _guardCalls.Count.ShouldEqual(1);
    }
}
