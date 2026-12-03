// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections;

/// <summary>
/// Represents the options for <see cref="HttpConnectionResolver"/>.
/// </summary>
public class HttpConnectionResolverOptions
{
    /// <summary>
    /// Gets or sets the endpoint the request is posted to.
    /// </summary>
    public Uri? Endpoint { get; set; }

    /// <summary>
    /// Gets or sets headers sent with every request, for instance an API key.
    /// </summary>
    public IDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets or sets how long to wait for the endpoint to answer.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets or sets how to authenticate to the endpoint with a bearer token. No bearer token is sent by default.
    /// </summary>
    public HttpConnectionResolverAuthenticationOptions Authentication { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether the resolution endpoint uses Arc's HTTPS-only, no-redirect transport. Defaults to false.
    /// </summary>
    /// <remarks>With strict transport enabled, plain HTTP requires <see cref="AllowLoopbackHttp"/> and a loopback endpoint.</remarks>
    public bool StrictTransport { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to allow plain HTTP to a loopback resolution endpoint when strict transport is enabled, for local development only. Defaults to false.
    /// </summary>
    public bool AllowLoopbackHttp { get; set; }
}
