// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_websocket_connection;

public class and_a_message_exceeds_the_size_limit : given.a_guarded_websocket_connection
{
    int _receivedBytes;

    void Establish() => _webSocket.Receive(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
        .Returns(call => Receive(call.Arg<ArraySegment<byte>>()));

    async Task Because() => await _hub.HandleWebSocketConnection(_context);

    [Fact]
    async Task should_close_with_message_too_big() =>
        await _webSocket.Received(1).Close(WebSocketCloseStatus.MessageTooBig, Arg.Any<string?>(), Arg.Any<CancellationToken>());

    WebSocketReceiveResult Receive(ArraySegment<byte> buffer)
    {
        _receivedBytes += buffer.Count;
        return _receivedBytes <= 128 * 1024
            ? new WebSocketReceiveResult(buffer.Count, System.Net.WebSockets.WebSocketMessageType.Text, false)
            : new WebSocketReceiveResult(0, System.Net.WebSockets.WebSocketMessageType.Close, true, WebSocketCloseStatus.NormalClosure, null);
    }
}
