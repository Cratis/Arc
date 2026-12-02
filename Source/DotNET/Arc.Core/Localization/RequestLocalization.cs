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
/// <param name="options">The validated localization options.</param>
internal sealed class RequestLocalization(LocalizationOptions options)
{
    const string AcceptLanguageHeader = "Accept-Language";
    const string CultureCookie = ".AspNetCore.Culture";
    const string CultureQueryParameter = "ui-culture";

    readonly CultureInfo _default = CultureInfo.GetCultureInfo(options.DefaultUICulture);
    readonly CultureInfo _formatting = CultureInfo.GetCultureInfo(options.FormattingCulture ?? string.Empty);
    readonly RequestCultureProvider[] _providers = options.Providers?.ToArray() ?? [RequestCultureProvider.AcceptLanguage];
    readonly Dictionary<string, CultureInfo> _supported = options.SupportedUICultures.ToDictionary(tag => tag, CultureInfo.GetCultureInfo, StringComparer.OrdinalIgnoreCase);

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
        uiCulture = Resolve(request);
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
        string.Equals(GetValue(context.Headers, "Upgrade"), "websocket", StringComparison.OrdinalIgnoreCase) ||
        GetValue(context.Headers, "Accept")?.Split(',').Any(AcceptsEventStream) == true;

    static bool AcceptsEventStream(string value) =>
        MediaTypeWithQualityHeaderValue.TryParse(value, out var mediaType) &&
        string.Equals(mediaType.MediaType, HttpRequestContextExtensions.SseContentType, StringComparison.OrdinalIgnoreCase) &&
        mediaType.Quality is null or > 0;

    CultureInfo Resolve(IHttpRequestContext context)
    {
        var transportCulture = MatchTransportCulture(context);
        if (transportCulture is not null)
        {
            return transportCulture;
        }

        foreach (var provider in _providers)
        {
            var match = provider switch
            {
                RequestCultureProvider.AcceptLanguage => MatchHeader(context.Headers.GetValueOrDefault(AcceptLanguageHeader)),
                RequestCultureProvider.QueryString => Match(GetValue(context.Query, CultureQueryParameter)),
                RequestCultureProvider.Cookie => Match(ReadCultureCookie(GetValue(context.Cookies, CultureCookie))),
                _ => null
            };

            if (match is not null)
            {
                return match;
            }
        }

        return _default;
    }

    CultureInfo? MatchTransportCulture(IHttpRequestContext context)
    {
        var tag = GetValue(context.Query, ObservableQueryHttp.TransportCultureQueryStringKey);
        return tag is not null && IsStreamRequest(context) ? _supported.GetValueOrDefault(tag) : null;
    }

    CultureInfo? MatchHeader(string? value)
    {
        if (value is null)
        {
            return null;
        }

        CultureInfo? best = null;
        var bestQuality = 0;
        foreach (var (language, quality) in AcceptLanguage.Read(value))
        {
            if (quality > bestQuality && Match(language) is { } match)
            {
                best = match;
                bestQuality = quality;
            }
        }

        return best;
    }

    CultureInfo? Match(string? language)
    {
        if (language is null || !AcceptLanguage.IsLanguageTag(language))
        {
            return null;
        }

        return MatchExactOrParent(language) ?? MatchUniqueRegional(language);
    }

    CultureInfo? MatchExactOrParent(string candidate)
    {
        CultureInfo? match;
        while (!_supported.TryGetValue(candidate, out match))
        {
            var separator = candidate.LastIndexOf('-');
            if (separator < 0)
            {
                return null;
            }

            candidate = candidate[..separator];
        }

        return match;
    }

    CultureInfo? MatchUniqueRegional(string language)
    {
        var prefix = language + "-";
        var regional = _supported.Values.Where(culture => culture.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return regional.Length == 1 ? regional[0] : null;
    }
}
