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

    /// <summary>
    /// Rejects an external client whose handler and redirect policy cannot be verified.
    /// </summary>
    /// <param name="httpClient">The client supplied by the caller.</param>
    /// <returns>The Arc-owned client.</returns>
    /// <exception cref="ArgumentException">The client is not owned by Arc.</exception>
    internal static HttpMessageInvoker RequireOwnedClient(HttpClient httpClient) => ReferenceEquals(httpClient, Instance)
        ? Instance
        : throw new ArgumentException("Connection resolution requires Arc's no-redirect HTTP transport. Use a constructor without an HttpClient.", nameof(httpClient));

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
