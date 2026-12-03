// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections;

/// <summary>
/// The exception that is thrown when the HTTP connection resolver client credentials token endpoint does not use HTTPS, or explicitly allowed loopback HTTP.
/// </summary>
public class ConnectionResolverTokenEndpointMustUseHttps : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionResolverTokenEndpointMustUseHttps"/> class.
    /// </summary>
    public ConnectionResolverTokenEndpointMustUseHttps()
        : this(strictTransport: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionResolverTokenEndpointMustUseHttps"/> class for the selected transport policy.
    /// </summary>
    /// <param name="strictTransport">Whether strict transport is enabled.</param>
    internal ConnectionResolverTokenEndpointMustUseHttps(bool strictTransport)
        : base($"ClientCredentials authentication for the HTTP connection resolver requires '{nameof(HttpConnectionResolverAuthenticationOptions.TokenEndpoint)}' to use HTTPS; HTTP is allowed only on loopback hosts{(strictTransport ? " with AllowLoopbackHttp enabled" : string.Empty)} for local development")
    {
    }
}
