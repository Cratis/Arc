// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace Cratis.Arc.Connections;

/// <summary>
/// Holds the <see cref="HttpClient"/> shared by everything that calls out over HTTP for connection resolution.
/// </summary>
static class ConnectionResolutionHttpClient
{
    /// <summary>
    /// Gets the shared transport with the platform's default redirect and proxy behavior.
    /// </summary>
    internal static HttpClient Legacy { get; } = new(new ResendOnClosedConnectionHandler(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) }));

    /// <summary>
    /// Gets the shared HTTPS transport without automatic redirects.
    /// </summary>
    internal static HttpClient Strict { get; } = new(new ResendOnClosedConnectionHandler(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }));

    static HttpClient Loopback { get; } = new(new ResendOnClosedConnectionHandler(CreateLoopbackHandler()));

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
    /// Creates the handler for loopback HTTP: no proxy, no redirects, and connections only to loopback addresses.
    /// </summary>
    /// <returns>The handler.</returns>
    internal static SocketsHttpHandler CreateLoopbackHandler() => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = ConnectToLoopbackOnly
    };

    /// <summary>
    /// Connects to a loopback address only, refusing any host that resolves off the local machine.
    /// </summary>
    /// <param name="context">The connection context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The connected stream.</returns>
    /// <exception cref="InvalidOperationException">The host has no loopback address, or the connection did not reach one.</exception>
    internal static async ValueTask<Stream> ConnectToLoopbackOnly(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0 || Array.Exists(addresses, address => !IPAddress.IsLoopback(address)))
        {
            throw new InvalidOperationException("Loopback HTTP may only connect to a loopback address.");
        }

#pragma warning disable CA2000 // Ownership passes to the returned NetworkStream; disposed on failure below.
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
#pragma warning restore CA2000
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            if (socket.RemoteEndPoint is not IPEndPoint remote || !IPAddress.IsLoopback(remote.Address))
            {
                throw new InvalidOperationException("Loopback HTTP may only connect to a loopback address.");
            }

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Checks whether a connection resolution endpoint uses a permitted transport.
    /// </summary>
    /// <param name="endpoint">The endpoint to check.</param>
    /// <param name="allowLoopbackHttp">Whether to allow HTTP on loopback hosts for local development.</param>
    /// <returns>Whether the endpoint is allowed.</returns>
    internal static bool IsAllowedEndpoint(Uri endpoint, bool allowLoopbackHttp) =>
        endpoint.IsAbsoluteUri &&
        (endpoint.Scheme == Uri.UriSchemeHttps || (allowLoopbackHttp && endpoint.Scheme == Uri.UriSchemeHttp && IsLoopbackHost(endpoint)));

    static bool IsLoopbackHost(Uri endpoint) =>
        string.Equals(endpoint.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));
}
