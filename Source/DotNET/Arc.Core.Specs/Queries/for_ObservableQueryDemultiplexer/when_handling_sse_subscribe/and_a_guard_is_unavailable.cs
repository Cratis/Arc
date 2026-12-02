// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

public class and_a_guard_is_unavailable : given.a_guarded_sse_connection
{
    [Theory]
    [InlineData(true, 42L, ObservableQueryHubMessageType.Unavailable, 200)]
    [InlineData(true, null, ObservableQueryHubMessageType.Unauthorized, 401)]
    [InlineData(false, 42L, ObservableQueryHubMessageType.Unauthorized, 401)]
    async Task should_use_only_the_opening_requests_capability_and_the_owning_revision(
        bool optIn, long? revision, ObservableQueryHubMessageType expected, int status)
    {
        _connectionContext.Query.Returns(new Dictionary<string, string> { ["supportsUnavailable"] = optIn ? "true" : "false" });
        _streamingData = new[] { "guarded" };
        _verdict = _ => ObservableQueryEmissionVerdict.Unavailable;
        _queryIds = [];

        await RunConnection(async () =>
        {
            var subscribe = CreateSubscribeContext(FirstQueryId, revision);
            subscribe.Query.Returns(new Dictionary<string, string> { ["supportsUnavailable"] = "true" });
            await _hub.HandleSSESubscribe(subscribe);
        });

        HubMessages.Single(_ => _.Type == ObservableQueryHubMessageType.Connected).SupportsUnavailable.ShouldEqual(optIn);
        var terminal = HubMessages.Single(_ => _.QueryId == FirstQueryId);
        terminal.Type.ShouldEqual(expected);
        terminal.Revision.ShouldEqual(revision);
        (terminal.Payload is null or System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Null }).ShouldBeTrue();
        _subscribeStatusCodes[FirstQueryId].ShouldEqual(status);
    }

    [Theory]
    [InlineData(42L, 43L)]
    async Task should_end_only_the_failed_stream_and_admit_a_new_revision(long initialRevision, long nextRevision)
    {
        _connectionContext.Query.Returns(new Dictionary<string, string> { ["supportsUnavailable"] = "true" });
        _queryIds = [FirstQueryId, SecondQueryId];

        await RunConnection(ContinueAfterSubscribing, initialRevision);

        async Task ContinueAfterSubscribing()
        {
            var affected = _correlationIds.First();
            _verdict = context => context.CorrelationId == affected
                ? ObservableQueryEmissionVerdict.Unavailable
                : ObservableQueryEmissionVerdict.Allow;
            _subject.OnNext(["first"]);
            await WaitFor(() => Volatile.Read(ref _unregisteredCount) == 1 && CountQueryResultsFor(SecondQueryId) == 1);

            await _hub.HandleSSESubscribe(CreateSubscribeContext(FirstQueryId, nextRevision));
            _subject.OnNext(["second"]);
            await WaitFor(() => CountQueryResultsFor(FirstQueryId) == 1 && CountQueryResultsFor(SecondQueryId) == 2);
        }

        var firstQueryFrames = HubMessages.Where(_ => _.QueryId == FirstQueryId).ToArray();
        firstQueryFrames.Select(_ => _.Type).ShouldContainOnly(ObservableQueryHubMessageType.Unavailable, ObservableQueryHubMessageType.QueryResult);
        firstQueryFrames[0].Revision.ShouldEqual(initialRevision);
        firstQueryFrames[1].Revision.ShouldEqual(nextRevision);
        _correlationIds.Count.ShouldEqual(3);
        _guardCalls.Count.ShouldEqual(4);
    }
}
