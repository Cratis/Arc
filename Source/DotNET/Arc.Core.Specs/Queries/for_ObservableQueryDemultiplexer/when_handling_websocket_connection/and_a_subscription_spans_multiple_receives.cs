// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_websocket_connection;

public class and_a_subscription_spans_multiple_receives : given.a_guarded_websocket_connection
{
    byte[] _subscription;
    int _offset;

    void Establish()
    {
        _streamingData = new[] { "result" };
        var arguments = new Dictionary<string, string?> { ["id"] = new string('a', 5_000) };
        _subscription = JsonSerializer.SerializeToUtf8Bytes(
            new ObservableQueryHubMessage
            {
                Type = ObservableQueryHubMessageType.Subscribe,
                QueryId = FirstQueryId,
                Payload = new ObservableQuerySubscriptionRequest(QueryName, arguments)
            },
            _arcOptions.Value.JsonSerializerOptions);
        _webSocket.Receive(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(call => Receive(call.Arg<ArraySegment<byte>>()));
    }

    async Task Because() => await _hub.HandleWebSocketConnection(_context);

    [Fact] void should_send_the_subscribed_query_result() => CountQueryResultsFor(FirstQueryId).ShouldEqual(1);

    async Task<WebSocketReceiveResult> Receive(ArraySegment<byte> buffer)
    {
        if (_offset == _subscription.Length)
        {
            await WaitFor(() => CountQueryResultsFor(FirstQueryId) > 0);
            return new WebSocketReceiveResult(0, System.Net.WebSockets.WebSocketMessageType.Close, true, WebSocketCloseStatus.NormalClosure, null);
        }

        var count = Math.Min(buffer.Count, _subscription.Length - _offset);
        _subscription.AsSpan(_offset, count).CopyTo(buffer.AsSpan());
        _offset += count;
        return new WebSocketReceiveResult(count, System.Net.WebSockets.WebSocketMessageType.Text, _offset == _subscription.Length);
    }
}
