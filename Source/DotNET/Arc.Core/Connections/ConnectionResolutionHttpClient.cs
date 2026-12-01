// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections;

/// <summary>
/// Holds the <see cref="HttpClient"/> shared by everything that calls out over HTTP for connection resolution.
/// </summary>
static class ConnectionResolutionHttpClient
{
    /// <summary>
    /// Gets the shared <see cref="HttpClient"/>.
    /// </summary>
    internal static HttpClient Instance { get; } = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    });

    static HttpClient Loopback { get; } = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    });

    /// <summary>
    /// Chooses a transport for an already validated endpoint. Plain HTTP must stay on the local host.
    /// </summary>
    /// <param name="endpoint">The validated endpoint.</param>
    /// <param name="transport">The regular HTTPS transport.</param>
    /// <param name="loopbackTransport">An optional internal transport for loopback HTTP requests.</param>
    /// <returns>The transport to use.</returns>
    internal static HttpMessageInvoker ForEndpoint(Uri endpoint, HttpMessageInvoker transport, HttpMessageInvoker? loopbackTransport = null) =>
        endpoint.Scheme == Uri.UriSchemeHttp ? loopbackTransport ?? Loopback : transport;

    /// <summary>
    /// Checks whether a connection resolution endpoint uses a permitted transport.
    /// </summary>
    /// <param name="endpoint">The endpoint to check.</param>
    /// <param name="allowLoopbackHttp">Whether to allow HTTP on loopback hosts for local development.</param>
    /// <returns>Whether the endpoint is allowed.</returns>
    internal static bool IsAllowedEndpoint(Uri endpoint, bool allowLoopbackHttp) =>
        endpoint.IsAbsoluteUri &&
        (endpoint.Scheme == Uri.UriSchemeHttps || (allowLoopbackHttp && endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback));
}
