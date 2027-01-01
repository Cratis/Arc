// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

public class and_a_subject_ends_with_queued_emissions : given.a_guarded_sse_connection
{
    readonly TaskCompletionSource _releaseFirstWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Subject<IEnumerable<string>> _secondSubject = new();

    void Establish() => _beforeWriteCompletes = _ => CountQueryResultsFor(FirstQueryId) == 1 ? _releaseFirstWrite.Task : Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_send_the_queued_results_before_ending_only_that_subscription(bool endsWithError)
    {
        await RunConnection(async () =>
        {
            _streamingData = _secondSubject;
            await _hub.HandleSSESubscribe(CreateSubscribeContext(SecondQueryId));

            try
            {
                _subject.OnNext(["first"]);
                await WaitFor(() => CountQueryResultsFor(FirstQueryId) == 1);
                _secondSubject.OnNext(["one"]);
                _secondSubject.OnNext(["two"]);
                _secondSubject.OnNext(["three"]);
                if (endsWithError)
                {
                    _secondSubject.OnError(new InvalidOperationException());
                }
                else
                {
                    _secondSubject.OnCompleted();
                }
            }
            finally
            {
                _releaseFirstWrite.TrySetResult();
            }

            await WaitFor(() => _unregisteredCount == 1);
            _subject.OnNext(["after"]);
            await WaitFor(() => CountQueryResultsFor(FirstQueryId) == 2);
        });

        List<(string? QueryId, ObservableQueryHubMessageType Type, string? Item)> expected =
        [
            (FirstQueryId, ObservableQueryHubMessageType.QueryResult, "first"),
            (SecondQueryId, ObservableQueryHubMessageType.QueryResult, "one"),
            (SecondQueryId, ObservableQueryHubMessageType.QueryResult, "two"),
            (SecondQueryId, ObservableQueryHubMessageType.QueryResult, "three")
        ];
        if (endsWithError)
        {
            expected.Add((SecondQueryId, ObservableQueryHubMessageType.Error, null));
        }

        expected.Add((FirstQueryId, ObservableQueryHubMessageType.QueryResult, "after"));
        HubMessages.Where(message =>
                string.Equals(message.QueryId, FirstQueryId, StringComparison.Ordinal) ||
                string.Equals(message.QueryId, SecondQueryId, StringComparison.Ordinal))
            .Select(message => (message.QueryId, message.Type, ReadItem(message)))
            .ShouldEqual(expected);
    }

    static string? ReadItem(ObservableQueryHubMessage message) => message.Type == ObservableQueryHubMessageType.QueryResult
        ? ((JsonElement)message.Payload!).GetProperty("data")[0].GetString()
        : null;
}
