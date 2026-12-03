// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if !NET11_0_OR_GREATER // System.Net.Http.Json is implicitly imported on net11.0.
using System.Net.Http.Json;
#endif
using Cratis.DependencyInjection;

namespace Cratis.Arc.Connections;

/// <summary>
/// Represents an <see cref="IConnectionResolverAccessTokenProvider"/> for the OAuth 2.0 client credentials grant.
/// </summary>
/// <remarks>
/// Posts <c>grant_type=client_credentials</c> with the client id, the client secret and the scope to the configured token endpoint,
/// and reads <c>access_token</c> and <c>expires_in</c> from the answer. A token without <c>expires_in</c> is used for one call only.
/// The secret and the token are never logged.
/// </remarks>
[IgnoreConvention]
public class ClientCredentialsAccessTokenProvider : IConnectionResolverAccessTokenProvider
{
    readonly HttpMessageInvoker _transport;
    readonly HttpMessageInvoker _legacyTransport;
    readonly HttpMessageInvoker? _loopbackTransport;
    readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientCredentialsAccessTokenProvider"/> class using Arc's shared transport.
    /// </summary>
    public ClientCredentialsAccessTokenProvider()
        : this(TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientCredentialsAccessTokenProvider"/> class using Arc's shared transport.
    /// </summary>
    /// <param name="timeProvider">The clock used to compute token expiry.</param>
    public ClientCredentialsAccessTokenProvider(TimeProvider timeProvider)
        : this(ConnectionResolutionHttpClient.Legacy, timeProvider)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientCredentialsAccessTokenProvider"/> class.
    /// </summary>
    /// <param name="httpClient">The client used to call the token endpoint when <see cref="HttpConnectionResolverAuthenticationOptions.StrictTransport"/> is off.</param>
    /// <param name="timeProvider">The clock used to compute token expiry.</param>
    public ClientCredentialsAccessTokenProvider(HttpClient httpClient, TimeProvider timeProvider)
        : this(ConnectionResolutionHttpClient.Strict, timeProvider, legacyTransport: httpClient)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientCredentialsAccessTokenProvider"/> class with an internal transport.
    /// </summary>
    /// <param name="transport">The internal HTTP transport.</param>
    /// <param name="timeProvider">The clock used to compute token expiry.</param>
    /// <param name="loopbackTransport">An optional internal transport for strict loopback HTTP requests.</param>
    /// <param name="legacyTransport">An optional separate transport for requests without strict transport.</param>
    internal ClientCredentialsAccessTokenProvider(
        HttpMessageInvoker transport,
        TimeProvider timeProvider,
        HttpMessageInvoker? loopbackTransport = null,
        HttpMessageInvoker? legacyTransport = null)
    {
        _transport = transport;
        _legacyTransport = legacyTransport ?? transport;
        _timeProvider = timeProvider;
        _loopbackTransport = loopbackTransport;
    }

    /// <inheritdoc/>
    public bool CanProvide(HttpConnectionResolverAuthenticationOptions options) =>
        options.Type == HttpConnectionResolverAuthenticationType.ClientCredentials;

    /// <inheritdoc/>
    /// <exception cref="ConnectionResolverTokenEndpointMustUseHttps">The token endpoint does not use HTTPS or permitted loopback HTTP.</exception>
    public async ValueTask<ConnectionResolverAccessToken> GetToken(HttpConnectionResolverAuthenticationOptions options, CancellationToken cancellationToken)
    {
        var tokenEndpoint = options.TokenEndpoint ?? throw NotConfigured(nameof(options.TokenEndpoint));
        var strict = options.StrictTransport;
        var allowed = strict
            ? ConnectionResolutionHttpClient.IsAllowedEndpoint(tokenEndpoint, options.AllowLoopbackHttp)
            : IsLegacyEndpoint(tokenEndpoint);
        if (!allowed)
        {
            throw new ConnectionResolverTokenEndpointMustUseHttps(strict);
        }

        var clientId = string.IsNullOrEmpty(options.ClientId) ? throw NotConfigured(nameof(options.ClientId)) : options.ClientId;
        var clientSecret = string.IsNullOrEmpty(options.ClientSecret) ? throw NotConfigured(nameof(options.ClientSecret)) : options.ClientSecret;

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret
        };
        if (!string.IsNullOrEmpty(options.Scope))
        {
            form["scope"] = options.Scope;
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint) { Content = new FormUrlEncodedContent(form) };
        var transport = strict
            ? ConnectionResolutionHttpClient.ForEndpoint(tokenEndpoint, _transport, _loopbackTransport)
            : _legacyTransport;
        using var response = await transport.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new ConnectionResolverAccessTokenRequestFailed(tokenEndpoint, clientId, options.Scope, response.StatusCode);
        }

        var issued = await response.Content.ReadFromJsonAsync(
            ConnectionResolutionJsonSerializerContext.Default.ClientCredentialsTokenResponse,
            cancellationToken);
        if (string.IsNullOrEmpty(issued?.AccessToken))
        {
            throw new ConnectionResolverAccessTokenRequestFailed(tokenEndpoint, clientId, options.Scope, response.StatusCode);
        }

        var now = _timeProvider.GetUtcNow();
        return new(issued.AccessToken, issued.ExpiresIn is { } seconds ? now.AddSeconds(seconds) : now);
    }

    static bool IsLegacyEndpoint(Uri endpoint) =>
        endpoint.IsAbsoluteUri &&
        (endpoint.Scheme == Uri.UriSchemeHttps || (endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback));

    static HttpConnectionResolverAuthenticationNotConfigured NotConfigured(string setting) =>
        new(HttpConnectionResolverAuthenticationType.ClientCredentials, setting);
}
