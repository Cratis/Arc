// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer;

/// <summary>
/// What a browser tab does with its live queries, against two replicas behind a load balancer without affinity: open a stream with
/// two queries, add a third on a new stream, which reaches the other replica, then close the first. Every update must arrive.
/// </summary>
[Collection("UsesCurrentDirectory")]
public class when_a_tab_streams_live_queries_from_two_replicas : two_replicas
{
    OpenStream _first = null!;
    OpenStream _second = null!;

    async Task Because()
    {
        _first = await OpenStream(("orders", _orders), ("customers", _customers));
        await _first.Next(frame => frame.Type == ObservableQueryHubMessageType.Connected);
        await _first.Result("orders", 1);
        await _first.Result("customers", 10);

        _second = await OpenStream(("orders", _orders), ("customers", _customers), ("products", _products));
        await _second.Next(frame => frame.Type == ObservableQueryHubMessageType.Connected);
        _first.Dispose();
        await _second.Result("orders", 1);
        await _second.Result("customers", 10);
        await _second.Result("products", 100);

        Orders.OnNext([1, 2]);
        await _second.Result("orders", 2);
    }

    [Fact] void should_open_the_streams_on_both_replicas() => _answered.Select(answer => answer.Replica).Distinct().Count().ShouldEqual(2);
    [Fact] void should_refuse_no_request() => _answered.TrueForAll(answer => answer.Status == HttpStatusCode.OK).ShouldBeTrue();

    void Destroy() => _second?.Dispose();
}
