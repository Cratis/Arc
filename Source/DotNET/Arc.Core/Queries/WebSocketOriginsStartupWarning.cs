// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries;

/// <summary>
/// Warns on startup when no trusted origins are configured for observable query WebSocket connections, so the
/// application can decide which origins may connect.
/// </summary>
/// <param name="arcOptions">The <see cref="ArcOptions"/> holding <see cref="QueryOptions.AllowedWebSocketOrigins"/>.</param>
/// <param name="logger">The <see cref="ILogger"/> to warn with.</param>
internal sealed class WebSocketOriginsStartupWarning(
    IOptions<ArcOptions> arcOptions,
    ILogger<WebSocketOriginsStartupWarning> logger) : IHostedService
{
    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (arcOptions.Value.Query.AllowedWebSocketOrigins is null)
        {
            logger.WebSocketOriginsNotRestricted();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
