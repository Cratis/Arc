// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_a_delta_frame_is_not_sent;

public class over_websocket : a_guarded_websocket_connection
{
    readonly delta_write_failure _scenario = new();

    void Establish()
    {
        _transferMode = "delta";
        _streamingData = _scenario.Items;
        _scenario.ObserveDeliveries(_healthTracker, FirstQueryId);
        _beforeSendCompletes = message => message.Type == ObservableQueryHubMessageType.QueryResult
            ? delta_write_failure.WriteAttempt(CountQueryResultsFor(FirstQueryId))
            : Task.CompletedTask;
    }

    Task Because() => RunConnection(() => _scenario.Emit(withKnownChanges: true));

    [Fact]
    void should_include_the_missed_item_in_the_next_delta()
    {
        var payload = (JsonElement)DataOfQueryResultsFor(FirstQueryId).Last();
        var result = payload.Deserialize<QueryResult>(_arcOptions.Value.JsonSerializerOptions)!;
        delta_write_failure.AddedIds(result).ShouldEqual([2, 3]);
    }
}
