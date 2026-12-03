// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Http;

/// <summary>
/// Implementation of <see cref="IHttpRequestContext"/> for <see cref="HttpListenerContext"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="HttpListenerRequestContext"/> class.
/// </remarks>
/// <param name="context">The <see cref="HttpListenerContext"/>.</param>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
public class HttpListenerRequestContext(HttpListenerContext context, IServiceProvider serviceProvider) : IHttpRequestContext, ICanReadQueryValues, ICanReadResponseHeaders, ICanReadForwardedIdentityRequest, ICanPreserveCallerCredentialHeaders
{
    readonly Dictionary<object, object?> _items = [];
    JsonSerializerOptions? _jsonOptions;
    IWebSocketContext? _webSockets;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Query { get; } = ParseQueryString(context.Request.QueryString);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Headers { get; } = ParseHeaders(context.Request.Headers);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Cookies { get; } = ParseCookies(context.Request.Cookies);

    /// <inheritdoc/>
    public string Host => HostName.WithoutPort(context.Request.UserHostName ?? string.Empty);

    /// <inheritdoc/>
    public string Path => context.Request.Url?.AbsolutePath ?? string.Empty;

    /// <inheritdoc/>
    public IEnumerable<string> HeaderNames => context.Request.Headers.AllKeys.OfType<string>();

    /// <inheritdoc/>
    public string? RawTarget => context.Request.RawUrl;

    /// <inheritdoc/>
    public string Method => context.Request.HttpMethod;

    /// <inheritdoc/>
    public IServiceProvider RequestServices { get; } = serviceProvider;

    /// <inheritdoc/>
    public CancellationToken RequestAborted => CancellationToken.None; // HttpListener doesn't provide cancellation token

    /// <inheritdoc/>
    public IWebSocketContext WebSockets => _webSockets ??= new HttpListenerWebSocketContext(context);

    /// <inheritdoc/>
    public ClaimsPrincipal User { get; set; } = (context.User as ClaimsPrincipal) ?? new ClaimsPrincipal();

    /// <inheritdoc/>
    public IDictionary<object, object?> Items => _items;

    /// <inheritdoc/>
    public bool IsHttps => context.Request.IsSecureConnection;

    /// <inheritdoc/>
    public string? ContentType
    {
        get => context.Response.ContentType;
        set => context.Response.ContentType = value;
    }

    /// <inheritdoc/>
    public int StatusCode
    {
        get => context.Response.StatusCode;
        set => context.Response.StatusCode = value;
    }

    /// <inheritdoc/>
    /// <remarks>HttpListener's last-value behavior cannot prove wire cardinality. Caller resolution must refuse this host.</remarks>
    bool ICanPreserveCallerCredentialHeaders.PreservesDuplicateCredentialHeaders => false;

    JsonSerializerOptions JsonSerializerOptions => _jsonOptions ??= RequestServices.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;

    /// <inheritdoc/>
    public IReadOnlyList<string> GetQueryValues(string name) => context.Request.QueryString.GetValues(name) ?? [];

    /// <inheritdoc/>
    public IReadOnlyList<string> GetHeaderValues(string name) => context.Request.Headers.GetValues(name) ?? [];

    /// <inheritdoc/>
    public async Task<object?> ReadBodyAsJson(Type type, CancellationToken cancellationToken = default)
    {
        if (context.Request.HasEntityBody && !IsJsonContentType(context.Request.ContentType))
        {
            throw new InvalidOperationException($"Unable to read the request as JSON because the request content type '{context.Request.ContentType}' is not a known JSON content type.");
        }

        using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
        var json = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }
        return JsonSerializer.Deserialize(json, JsonSerializerOptions.ResolveTypeInfo(type));
    }

    /// <inheritdoc/>
    public void SetStatusCode(int statusCode)
    {
        context.Response.StatusCode = statusCode;
    }

    /// <inheritdoc/>
    public void SetResponseHeader(string name, string value)
    {
        // HttpListener cannot run a callback at response start. Preserve the cookie policy when an
        // endpoint applies its own Cache-Control (including SSE) after the localization middleware.
        if (name.Equals("Cache-Control", StringComparison.OrdinalIgnoreCase) &&
            context.Response.Headers[name] == "no-store, private" &&
            RequestServices.GetService<IOptions<ArcOptions>>()?.Value.Localization?.Providers?.Contains(RequestCultureProvider.Cookie) == true)
        {
            return;
        }

        context.Response.Headers[name] = value;
    }

    /// <inheritdoc/>
    public string? GetResponseHeader(string name) => context.Response.Headers[name];

    /// <inheritdoc/>
    public async Task WriteResponseAsJson(object? value, Type type, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.ContentType = "application/json";
        var json = JsonSerializer.Serialize(value, JsonSerializerOptions.ResolveTypeInfo(type));
        var buffer = Encoding.UTF8.GetBytes(json);
        await context.Response.OutputStream.WriteAsync(buffer, cancellationToken);
    }

    /// <inheritdoc/>
    public void AppendCookie(string key, string value, CookieOptions options)
    {
        var cookieHeader = BuildSetCookieHeader(new SetCookie(key, value, options));
        context.Response.AppendHeader("Set-Cookie", cookieHeader);
    }

    /// <inheritdoc/>
    public void RemoveCookie(string key)
    {
        var expiredOptions = new CookieOptions
        {
            Expires = DateTimeOffset.Now.AddDays(-1),
            Path = "/"
        };
        var cookieHeader = BuildSetCookieHeader(new SetCookie(key, string.Empty, expiredOptions));
        context.Response.AppendHeader("Set-Cookie", cookieHeader);
    }

    /// <inheritdoc/>
    public async Task Write(string text, CancellationToken cancellationToken = default)
    {
        var buffer = Encoding.UTF8.GetBytes(text);
        await context.Response.OutputStream.WriteAsync(buffer, cancellationToken);
        await context.Response.OutputStream.FlushAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteBytes(byte[] data, CancellationToken cancellationToken = default)
    {
        context.Response.ContentLength64 = data.Length;
        await context.Response.OutputStream.WriteAsync(data, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteStream(Stream stream, CancellationToken cancellationToken = default)
    {
        context.Response.ContentLength64 = stream.Length;
        await stream.CopyToAsync(context.Response.OutputStream, cancellationToken);
    }

    static ReadOnlyDictionary<string, string> ParseQueryString(NameValueCollection? queryString) =>
        queryString is null ? new Dictionary<string, string>().AsReadOnly() : ParseNameValues(queryString);

    static ReadOnlyDictionary<string, string> ParseHeaders(NameValueCollection headers) => ParseNameValues(headers);

    static ReadOnlyDictionary<string, string> ParseNameValues(NameValueCollection values)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in values.AllKeys.OfType<string>())
        {
            result[key] = values[key] ?? string.Empty;
        }
        return result.AsReadOnly();
    }

    static ReadOnlyDictionary<string, string> ParseCookies(CookieCollection cookies)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Cookie cookie in cookies)
        {
            result[cookie.Name] = cookie.Value;
        }
        return result.AsReadOnly();
    }

    static string BuildSetCookieHeader(SetCookie cookie)
    {
        var options = cookie.Options;
        var builder = new StringBuilder();
        builder.Append($"{cookie.Key}={cookie.Value}");

        if (!string.IsNullOrEmpty(options.Path))
        {
            builder.Append($"; Path={options.Path}");
        }

        if (!string.IsNullOrEmpty(options.Domain))
        {
            builder.Append($"; Domain={options.Domain}");
        }

        if (options.Expires.HasValue)
        {
            builder.Append($"; Expires={options.Expires.Value.UtcDateTime:R}");
        }

        if (options.HttpOnly)
        {
            builder.Append("; HttpOnly");
        }

        if (options.Secure)
        {
            builder.Append("; Secure");
        }

        if (options.SameSite != SameSiteMode.Unspecified)
        {
            builder.Append($"; SameSite={options.SameSite}");
        }

        return builder.ToString();
    }

    static bool IsJsonContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed) && parsed.MediaType is { } mediaType &&
        (mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) ||
            (mediaType.StartsWith("application/", StringComparison.OrdinalIgnoreCase) && mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)));

    sealed record SetCookie(string Key, string Value, CookieOptions Options);
}
