// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries;

/// <summary>
/// Represents the options for observable queries.
/// </summary>
public class QueryOptions
{
    /// <summary>
    /// Gets or sets the keep-alive interval for observable query hub connections.
    /// The hub sends a keep-alive message only when no other message has been sent within this interval.
    /// Set to <see cref="TimeSpan.Zero"/> or a negative value to disable keep-alive.
    /// Defaults to 30 seconds.
    /// </summary>
    public TimeSpan KeepAliveInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets the origins that may open observable query WebSocket connections from a browser, in addition to the
    /// origin the application itself is served from. Setting at least one entry restricts connections to those origins. Entries are origins such as <c>https://app.example.com</c>; a single
    /// <c>*</c> entry accepts any origin. Connections without an <c>Origin</c> header, as sent by non-browser clients, are
    /// always accepted. While the setting is not configured (null), connections from any origin are accepted; once it is
    /// configured, even as an empty list, only the application's own origin and the listed origins are accepted.
    /// </summary>
    public IList<string>? AllowedWebSocketOrigins { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of emissions that may be pending for one observable query subscription at a time.
    /// The count includes the emission being processed and the ones waiting behind it. A consumer that falls further behind
    /// has its subscription terminated (observable query hub) or its connection closed (single-query endpoints) instead of
    /// letting the server queue emissions without bound; the client can reconnect and receives a fresh result.
    /// Must be at least 1. Defaults to 256.
    /// </summary>
    public int MaxQueuedEmissionsPerSubscription { get; set; } = 256;

    /// <summary>
    /// Gets or sets a value indicating whether a hub SSE connection may carry its first subscription in the
    /// <c>subscribe</c> query string parameter of the GET request. A GET with credentials is not preflighted by browsers,
    /// so it is off by default. When on, requests with an <c>Origin</c> that is not the application's own origin or listed
    /// in <see cref="AllowedWebSocketOrigins"/>, or that are marked <c>Sec-Fetch-Site: cross-site</c> without an <c>Origin</c>,
    /// are refused before any query runs. When off, <c>subscribe</c> is refused and the capability is not advertised.
    /// Defaults to false.
    /// </summary>
    public bool SingleRequestSubscribe { get; set; }
}
