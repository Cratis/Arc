// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Http;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>
/// ASP.NET Core implementation of <see cref="IHttpRequestContext"/>.
/// </summary>
/// <param name="httpContext">The ASP.NET Core <see cref="HttpContext"/>.</param>
public class AspNetCoreHttpRequestContext(HttpContext httpContext) : IHttpRequestContext, ICanReadQueryValues, ICanReadResponseHeaders, IAuthorizationRequestContext, ICanReadForwardedIdentityRequest, ICanPreserveCallerCredentialHeaders, ICanReadClientCertificate, ICheckRejectedCredential
{
    readonly AsyncLocal<Selection?> _selected = new();
    JsonSerializerOptions? _jsonOptions;

    /// <inheritdoc/>
    X509Certificate2? ICanReadClientCertificate.TransportClientCertificate =>
        httpContext.Features.Get<ISslStreamFeature>()?.SslStream is { IsAuthenticated: true, IsEncrypted: true, RemoteCertificate: { } certificate }
            ? new X509Certificate2(certificate)
            : null;

    /// <inheritdoc/>
    bool ICanPreserveCallerCredentialHeaders.PreservesDuplicateCredentialHeaders => true;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Query => httpContext.Request.Query.ToDictionary(
        kvp => kvp.Key,
        kvp => kvp.Value.ToString());

    /// <inheritdoc/>
    /// <remarks>
    /// HTTP header names are case-insensitive, and HTTP/2 lowercases them on the wire. The lookup is therefore
    /// case-insensitive so a configured header such as <c>Tenant-ID</c> still matches when it arrives as
    /// <c>tenant-id</c>. This mirrors the self-hosted <c>HttpListenerRequestContext</c>.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Headers => httpContext.Request.Headers.ToDictionary(
        kvp => kvp.Key,
        kvp => kvp.Value.ToString(),
        StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Cookies => httpContext.Request.Cookies.ToDictionary(
        kvp => kvp.Key,
        kvp => kvp.Value);

    /// <inheritdoc/>
    public string Host => httpContext.Request.Host.Host;

    /// <inheritdoc/>
    public string Path => httpContext.Request.Path;

    /// <inheritdoc/>
    public IEnumerable<string> HeaderNames => httpContext.Request.Headers.Keys;

    /// <inheritdoc/>
    public string? RawTarget => httpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget;

    /// <inheritdoc/>
    public string Method => httpContext.Request.Method;

    /// <inheritdoc/>
    public IServiceProvider RequestServices => _selected.Value?.Services ?? httpContext.RequestServices;

    /// <inheritdoc/>
    public CancellationToken RequestAborted => httpContext.RequestAborted;

    /// <inheritdoc/>
    public IWebSocketContext WebSockets { get; } = new AspNetCoreWebSocketContext(httpContext);

    /// <inheritdoc/>
    public ClaimsPrincipal User
    {
        get => _selected.Value?.Principal ?? httpContext.User;
        set
        {
            if (_selected.Value is { } selection)
            {
                _selected.Value = new Selection(value, selection.Services);
            }
            else
            {
                httpContext.User = value;
            }
        }
    }

    /// <inheritdoc/>
    public IDictionary<object, object?> Items => httpContext.Items;

    /// <inheritdoc/>
    public bool IsHttps => httpContext.Request.IsHttps;

    /// <inheritdoc/>
    public string? ContentType
    {
        get => httpContext.Response.ContentType;
        set => httpContext.Response.ContentType = value;
    }

    /// <inheritdoc/>
    public int StatusCode
    {
        get => httpContext.Response.StatusCode;
        set => httpContext.Response.StatusCode = value;
    }

    JsonSerializerOptions JsonSerializerOptions => _jsonOptions ??= httpContext.RequestServices.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;

    /// <inheritdoc/>
    Task<bool> ICheckRejectedCredential.HasRejectedCredential(MemberInfo target, bool hostPolicyOnly, CancellationToken cancellationToken) =>
        AspNetCoreRejectedCredential.IsPresent(httpContext, target, hostPolicyOnly, cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<string> GetQueryValues(string name) => httpContext.Request.Query[name].Select(value => value ?? string.Empty).ToArray();

    /// <inheritdoc/>
    public IReadOnlyList<string> GetHeaderValues(string name) => httpContext.Request.Headers[name].Select(value => value ?? string.Empty).ToArray();

    /// <inheritdoc/>
    public async Task<object?> ReadBodyAsJson(Type type, CancellationToken cancellationToken = default)
    {
        return await httpContext.Request.ReadFromJsonAsync(JsonSerializerOptions.ResolveTypeInfo(type), cancellationToken: cancellationToken);
    }

    /// <inheritdoc/>
    public void SetStatusCode(int statusCode)
    {
        httpContext.Response.StatusCode = statusCode;
    }

    /// <inheritdoc/>
    public void SetResponseHeader(string name, string value)
    {
        httpContext.Response.Headers[name] = value;
    }

    /// <inheritdoc/>
    public string? GetResponseHeader(string name) =>
        httpContext.Response.Headers.TryGetValue(name, out var value) ? value.ToString() : null;

    /// <inheritdoc/>
    public async Task WriteResponseAsJson(object? value, Type type, CancellationToken cancellationToken = default)
    {
        await httpContext.Response.WriteAsJsonAsync(value, JsonSerializerOptions.ResolveTypeInfo(type), cancellationToken: cancellationToken);
    }

    /// <inheritdoc/>
    public void AppendCookie(string key, string value, Arc.Http.CookieOptions options)
    {
        var aspNetCoreOptions = new Microsoft.AspNetCore.Http.CookieOptions
        {
            HttpOnly = options.HttpOnly,
            Secure = options.Secure,
            SameSite = options.SameSite switch
            {
                Arc.Http.SameSiteMode.None => Microsoft.AspNetCore.Http.SameSiteMode.None,
                Arc.Http.SameSiteMode.Lax => Microsoft.AspNetCore.Http.SameSiteMode.Lax,
                Arc.Http.SameSiteMode.Strict => Microsoft.AspNetCore.Http.SameSiteMode.Strict,
                _ => Microsoft.AspNetCore.Http.SameSiteMode.Unspecified
            },
            Path = options.Path,
            Expires = options.Expires,
            MaxAge = options.MaxAge,
            Domain = options.Domain
        };
        httpContext.Response.Cookies.Append(key, value, aspNetCoreOptions);
    }

    /// <inheritdoc/>
    public void RemoveCookie(string key)
    {
        httpContext.Response.Cookies.Delete(key);
    }

    /// <inheritdoc/>
    public async Task Write(string text, CancellationToken cancellationToken = default)
    {
        await httpContext.Response.WriteAsync(text, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteBytes(byte[] data, CancellationToken cancellationToken = default)
    {
        await httpContext.Response.Body.WriteAsync(data, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteStream(Stream stream, CancellationToken cancellationToken = default)
    {
        await stream.CopyToAsync(httpContext.Response.Body, cancellationToken);
    }

    /// <inheritdoc/>
    public IDisposable BeginSelectedPrincipal(ClaimsPrincipal principal, IServiceProvider services)
    {
        var previous = _selected.Value;
        _selected.Value = new Selection(principal, services);
        return new SelectedScope(this, previous);
    }

    sealed record Selection(ClaimsPrincipal Principal, IServiceProvider Services);

    sealed class SelectedScope(AspNetCoreHttpRequestContext request, Selection? previous) : IDisposable
    {
        public void Dispose() => request._selected.Value = previous;
    }
}
