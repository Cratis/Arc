// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net.Http.Headers;
using Cratis.Arc.Http;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Localization;

/// <summary>
/// A validated, host-independent request localization policy.
/// </summary>
internal sealed class RequestLocalization
{
    const string AcceptLanguageHeader = "Accept-Language";
    const string CultureCookie = ".AspNetCore.Culture";
    const string CultureQueryParameter = "ui-culture";

    readonly string _default;
    readonly CultureInfo _formatting;
    readonly RequestCultureProvider[] _providers;
    readonly string[] _supported;
    readonly LanguageAliases _aliases;
    readonly LanguageTagMatcher _matcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestLocalization"/> class.
    /// </summary>
    /// <param name="options">The validated localization options.</param>
    internal RequestLocalization(LocalizationOptions options)
    {
        _default = options.DefaultUICulture;
        _formatting = CultureInfo.GetCultureInfo(options.FormattingCulture ?? string.Empty);
        _providers = options.Providers?.ToArray() ?? [RequestCultureProvider.AcceptLanguage];
        _supported = [.. options.SupportedUICultures];
        _aliases = LanguageAliases.Create(options.Aliases) ?? throw new ArgumentException("Invalid UI language aliases.", nameof(options));
        _matcher = new(_supported, _aliases);
    }

    /// <summary>
    /// Gets whether a cookie can affect the response, including when the current request has no cookie.
    /// </summary>
    bool UsesCookies => _providers.Contains(RequestCultureProvider.Cookie);

    /// <summary>
    /// Negotiates a UI culture and enters its scope for this request.
    /// </summary>
    /// <param name="request">The incoming request.</param>
    /// <param name="uiCulture">The negotiated UI culture.</param>
    /// <returns>The scope to dispose at the end of the request.</returns>
    internal RequestCultureScope Begin(IHttpRequestContext request, out CultureInfo uiCulture)
    {
        uiCulture = CultureInfo.GetCultureInfo(Resolve(request));
        return new RequestCultureScope(_formatting, uiCulture);
    }

    /// <summary>
    /// Sets the response language and its HTTP caching policy.
    /// </summary>
    /// <param name="context">The current request context.</param>
    /// <param name="uiCulture">The negotiated UI culture.</param>
    internal void ApplyResponseHeaders(IHttpRequestContext context, CultureInfo uiCulture)
    {
        context.SetResponseHeader("Content-Language", uiCulture.Name);
        if (_providers.Contains(RequestCultureProvider.AcceptLanguage))
        {
            context.AddVaryResponseHeaderToken(AcceptLanguageHeader);
        }

        if (UsesCookies)
        {
            context.SetNoStoreResponseHeaders();
        }
    }

    static string? GetValue(IReadOnlyDictionary<string, string> values, string name) =>
        values.TryGetValue(name, out var value) ? value : values.FirstOrDefault(pair => pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    static string? ReadCultureCookie(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var parts = Uri.UnescapeDataString(value).Split('|');
        if (parts is not [var culture, var uiCulture] || !culture.StartsWith("c=", StringComparison.Ordinal) ||
            !uiCulture.StartsWith("uic=", StringComparison.Ordinal))
        {
            return null;
        }

        return uiCulture.Length > 4 ? uiCulture[4..] : culture[2..];
    }

    static bool IsStreamRequest(IHttpRequestContext context) =>
        context.WebSockets.IsWebSocketRequest ||
        (string.Equals(context.Method, "GET", StringComparison.OrdinalIgnoreCase) &&
         (string.Equals(context.Path, ObservableQueryDemultiplexerEndpointMapper.SseRoute, StringComparison.OrdinalIgnoreCase) ||
          GetValue(context.Headers, "Accept")?.Split(',').Any(AcceptsEventStream) == true));

    static bool AcceptsEventStream(string value) =>
        MediaTypeWithQualityHeaderValue.TryParse(value, out var mediaType) &&
        string.Equals(mediaType.MediaType, HttpRequestContextExtensions.SseContentType, StringComparison.OrdinalIgnoreCase) &&
        mediaType.Quality is null or > 0;

    string Resolve(IHttpRequestContext context)
    {
        if (MatchTransportCulture(context) is { } transportCulture)
        {
            return transportCulture;
        }

        AcceptLanguage? header = null;
        foreach (var provider in _providers)
        {
            string? match;
            switch (provider)
            {
                case RequestCultureProvider.AcceptLanguage:
                    header = AcceptLanguage.Read(GetValue(context.Headers, AcceptLanguageHeader), _aliases);
                    match = header.Match(_matcher, _default, _supported);
                    break;
                case RequestCultureProvider.QueryString:
                    match = _matcher.Match(GetValue(context.Query, CultureQueryParameter));
                    break;
                case RequestCultureProvider.Cookie:
                    match = _matcher.Match(ReadCultureCookie(GetValue(context.Cookies, CultureCookie)));
                    break;
                default:
                    match = null;
                    break;
            }

            if (match is not null)
            {
                return match;
            }
        }

        return header?.FirstEligible(_default, _supported) ?? _default;
    }

    string? MatchTransportCulture(IHttpRequestContext context) =>
        context is ICanReadQueryValues query && IsStreamRequest(context) &&
        query.GetQueryValues(ObservableQueryHttp.TransportCultureQueryStringKey) is [var tag]
            ? _matcher.Match(tag)
            : null;
}
