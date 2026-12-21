// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_a_delta_frame_is_not_sent;

public class over_sse_without_guards : a_guarded_sse_connection
{
    readonly delta_write_failure _scenario = new();

    void Establish()
    {
        UseGuards(_emissionGuards);
        _transferMode = "delta";
        _streamingData = _scenario.Items;
        _beforeWriteCompletes = _ => HubMessages.Last().Type == ObservableQueryHubMessageType.QueryResult
            ? delta_write_failure.WriteAttempt(CountQueryResultsFor(FirstQueryId))
            : Task.CompletedTask;
    }

    Task Because() => RunConnection(() => _scenario.Emit(attempt => WaitFor(() => CountQueryResultsFor(FirstQueryId) == attempt)));

    [Fact]
    void should_include_the_missed_item_in_the_next_delta() =>
        delta_write_failure.AddedIds(QueryResultsFor(FirstQueryId).Last()).ShouldEqual([2, 3]);
}
