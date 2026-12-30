// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using System.Text.Json;
using Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer;

/// <summary>
/// Why the default carries the subscriptions on the stream: a shared stream's subscribe request names a stream held by one replica, and
/// without affinity it reaches the other one.
/// </summary>
[Collection("UsesCurrentDirectory")]
public class when_a_shared_stream_subscribes_on_another_replica : two_replicas
{
    HttpStatusCode _subscribed;

    async Task Because()
    {
        using var stream = new OpenStream(
            await _client.GetAsync(ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpCompletionOption.ResponseHeadersRead, global::Xunit.TestContext.Current.CancellationToken),
            _json);
        var connected = await stream.Next(frame => frame.Type == ObservableQueryHubMessageType.Connected);
        var body = JsonSerializer.Serialize(new { connectionId = ((JsonElement)connected.Payload!).GetString(), queryId = "orders", revision = 1, request = new { queryName = _orders } });
        using var subscribe = await _client.PostAsync(
            ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute,
            new StringContent(body, Encoding.UTF8, "application/json"),
            global::Xunit.TestContext.Current.CancellationToken);
        _subscribed = subscribe.StatusCode;
    }

    [Fact] void should_not_find_the_stream() => _subscribed.ShouldEqual(HttpStatusCode.NotFound);
}
