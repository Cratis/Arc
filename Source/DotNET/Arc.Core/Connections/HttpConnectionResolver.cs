// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
#if !NET11_0_OR_GREATER // System.Net.Http.Json is implicitly imported on net11.0.
using System.Net.Http.Json;
#endif
using Cratis.DependencyInjection;

namespace Cratis.Arc.Connections;

/// <summary>
/// Represents an <see cref="IConnectionResolver"/> that resolves by calling an HTTP endpoint.
/// </summary>
/// <remarks>
/// <para>
/// The request is posted as JSON — <c>{ "storage": "SqlServer", "purpose": "Runtime", "scope": { "tenant": "acme" } }</c> —
/// and the endpoint answers with a <see cref="ResolvedConnection"/> as JSON, where every property is optional. An endpoint
/// answering <c>204 No Content</c> leaves the configured connection as it is. Any other unsuccessful status fails.
/// </para>
/// <para>
/// With <see cref="HttpConnectionResolverOptions.Authentication"/> configured, every request carries <c>Authorization: Bearer</c>
/// with a cached token. When the endpoint answers <c>401 Unauthorized</c>, the token is dropped and the request is sent once more
/// with a fresh one.
/// </para>
/// <para>
/// The answer typically carries credentials. It is never logged or persisted, and neither are bearer tokens.
/// </para>
/// </remarks>
[IgnoreConvention]
public class HttpConnectionResolver : IConnectionResolver
{
    readonly HttpConnectionResolverOptions _options;
    readonly HttpMessageInvoker _transport;
    readonly Uri _endpoint;
    readonly ConnectionResolverAccessTokens? _accessTokens;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpConnectionResolver"/> class using Arc's no-redirect transport.
    /// </summary>
    /// <param name="options">The <see cref="HttpConnectionResolverOptions"/>.</param>
    public HttpConnectionResolver(HttpConnectionResolverOptions options)
        : this(options, [new ClientCredentialsAccessTokenProvider()], TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpConnectionResolver"/> class using Arc's no-redirect transport.
    /// </summary>
    /// <param name="options">The <see cref="HttpConnectionResolverOptions"/>.</param>
    /// <param name="accessTokenProviders">The token providers to choose from. The first that can provide is used.</param>
    /// <param name="timeProvider">The clock used to check token expiry.</param>
    public HttpConnectionResolver(
        HttpConnectionResolverOptions options,
        IEnumerable<IConnectionResolverAccessTokenProvider> accessTokenProviders,
        TimeProvider timeProvider)
        : this(options, (HttpMessageInvoker)ConnectionResolutionHttpClient.Instance, accessTokenProviders, timeProvider)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpConnectionResolver"/> class using Arc's no-redirect transport.
    /// </summary>
    /// <param name="options">The <see cref="HttpConnectionResolverOptions"/>.</param>
    /// <param name="httpClient">The transport. External clients cannot be verified and are not supported.</param>
    /// <exception cref="ArgumentException">The HTTP client is not owned by Arc.</exception>
    public HttpConnectionResolver(HttpConnectionResolverOptions options, HttpClient httpClient)
        : this(options, ConnectionResolutionHttpClient.RequireOwnedClient(httpClient), [new ClientCredentialsAccessTokenProvider()], TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpConnectionResolver"/> class using Arc's no-redirect transport.
    /// </summary>
    /// <param name="options">The <see cref="HttpConnectionResolverOptions"/>.</param>
    /// <param name="httpClient">The transport. External clients cannot be verified and are not supported.</param>
    /// <param name="accessTokenProviders">The token providers to choose from. The first that can provide is used.</param>
    /// <param name="timeProvider">The clock used to check token expiry.</param>
    /// <exception cref="ArgumentException">The HTTP client is not owned by Arc.</exception>
    public HttpConnectionResolver(
        HttpConnectionResolverOptions options,
        HttpClient httpClient,
        IEnumerable<IConnectionResolverAccessTokenProvider> accessTokenProviders,
        TimeProvider timeProvider)
        : this(options, ConnectionResolutionHttpClient.RequireOwnedClient(httpClient), accessTokenProviders, timeProvider)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpConnectionResolver"/> class with an internal transport.
    /// </summary>
    /// <param name="options">The <see cref="HttpConnectionResolverOptions"/>.</param>
    /// <param name="transport">The internal HTTP transport.</param>
    /// <param name="accessTokenProviders">The token providers to choose from. The first that can provide is used.</param>
    /// <param name="timeProvider">The clock used to check token expiry.</param>
    internal HttpConnectionResolver(
        HttpConnectionResolverOptions options,
        HttpMessageInvoker transport,
        IEnumerable<IConnectionResolverAccessTokenProvider> accessTokenProviders,
        TimeProvider timeProvider)
    {
        _options = options;
        _endpoint = GetEndpoint(options);
        _transport = ConnectionResolutionHttpClient.ForEndpoint(_endpoint, transport);
        _accessTokens = CreateAccessTokens(options, accessTokenProviders, timeProvider);
    }

    /// <inheritdoc/>
    public async Task<ResolvedConnection> Resolve(ConnectionRequest request, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.Timeout);

        var (response, token) = await Send(request, timeout.Token);
        if (response.StatusCode == HttpStatusCode.Unauthorized && token is not null)
        {
            response.Dispose();
            _accessTokens!.Invalidate(token);
            (response, _) = await Send(request, timeout.Token);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return ResolvedConnection.Unchanged;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new ConnectionResolutionFailed(_endpoint, response.StatusCode);
            }

            var resolved = await response.Content.ReadFromJsonAsync(
                ConnectionResolutionJsonSerializerContext.Default.ResolvedConnection,
                timeout.Token);

            return resolved ?? ResolvedConnection.Unchanged;
        }
    }

    static Uri GetEndpoint(HttpConnectionResolverOptions options)
    {
        var endpoint = options.Endpoint ?? throw new HttpConnectionResolverEndpointNotConfigured();
        return ConnectionResolutionHttpClient.IsAllowedEndpoint(endpoint, options.AllowLoopbackHttp)
            ? endpoint
            : throw new HttpConnectionResolverEndpointMustUseHttps();
    }

    static ConnectionResolverAccessTokens? CreateAccessTokens(
        HttpConnectionResolverOptions options,
        IEnumerable<IConnectionResolverAccessTokenProvider> accessTokenProviders,
        TimeProvider timeProvider)
    {
        var authentication = options.Authentication;
        if (authentication.Type == HttpConnectionResolverAuthenticationType.None)
        {
            return null;
        }

        if (options.Headers.Keys.Any(name => string.Equals(name, "Authorization", StringComparison.OrdinalIgnoreCase)))
        {
            throw new HttpConnectionResolverAuthorizationHeaderConflict(authentication.Type);
        }

        var provider = accessTokenProviders.FirstOrDefault(_ => _.CanProvide(authentication))
            ?? throw new HttpConnectionResolverAuthenticationNotSupported(authentication.Type);

        return new(provider, authentication, timeProvider);
    }

    async Task<(HttpResponseMessage Response, string? Token)> Send(ConnectionRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = JsonContent.Create(
                new HttpConnectionRequest(request.Storage, request.Purpose, request.Scope),
                ConnectionResolutionJsonSerializerContext.Default.HttpConnectionRequest)
        };

        foreach (var (name, value) in _options.Headers)
        {
            message.Headers.TryAddWithoutValidation(name, value);
        }

        string? token = null;
        if (_accessTokens is not null)
        {
            token = await _accessTokens.Get(cancellationToken);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return (await _transport.SendAsync(message, cancellationToken), token);
    }
}
