// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;

namespace Cratis.Arc.Http;

/// <summary>Closes the sending side of a socket while its receive loop is still running.</summary>
internal interface ICanCloseWebSocketOutput
{
    /// <summary>Sends a close frame without waiting for the peer to send its own.</summary>
    /// <param name="status">The closing status to send.</param>
    /// <param name="cancellationToken">The cancellation token for the send.</param>
    /// <returns>A task that completes when the close frame has been sent.</returns>
    Task CloseOutput(WebSocketCloseStatus status, CancellationToken cancellationToken);
}
