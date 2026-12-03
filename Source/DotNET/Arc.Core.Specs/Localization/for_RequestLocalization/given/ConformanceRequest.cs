// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Localization.for_RequestLocalization.given;

class ConformanceRequest : IHttpRequestContext, ICanReadResponseHeaders
{
    public IReadOnlyDictionary<string, string> Query { get; set; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Cookies { get; set; } = new Dictionary<string, string>();
    public string Host => "localhost";
    public string Path { get; set; } = "/probe";
    public string Method { get; set; } = "GET";
    public IServiceProvider RequestServices => throw new NotSupportedException();
    public CancellationToken RequestAborted => default;
    public IWebSocketContext WebSockets { get; } = Substitute.For<IWebSocketContext>();
    public ClaimsPrincipal User { get; set; } = new();
    public IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
    public bool IsHttps => false;
    public string? ContentType { get; set; }
    public int StatusCode { get; set; }
    public Dictionary<string, string> ResponseHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<object?> ReadBodyAsJson(Type type, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public void SetStatusCode(int statusCode) => StatusCode = statusCode;
    public void SetResponseHeader(string name, string value) => ResponseHeaders[name] = value;
    public string? GetResponseHeader(string name) => ResponseHeaders.GetValueOrDefault(name);
    public void AppendCookie(string key, string value, CookieOptions options) => throw new NotSupportedException();
    public void RemoveCookie(string key) => throw new NotSupportedException();
    public Task Write(string text, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task WriteBytes(byte[] data, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task WriteStream(Stream stream, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task WriteResponseAsJson(object? value, Type type, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    internal sealed class WithQueryValues(string[] values) : ConformanceRequest, ICanReadQueryValues
    {
        public IReadOnlyList<string> GetQueryValues(string name) =>
            name == ObservableQueryHttp.TransportCultureQueryStringKey ? values : [];
    }
}
