// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Localization.for_RequestLocalization.given;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Localization.for_RequestLocalization;

public class when_running_the_shared_vectors
{
    static readonly Dictionary<string, LocalizationCase> _cases = LoadCases();

    public static TheoryData<string> Cases() => new(_cases.Keys);

    [Theory]
    [MemberData(nameof(Cases))]
    public void should_select_the_expected_language(string id)
    {
        var spec = _cases[id];
        var localization = new RequestLocalization(new LocalizationOptions
        {
            SupportedUICultures = spec.Languages,
            DefaultUICulture = spec.Default,
            Aliases = spec.Aliases ?? [],
            Providers = spec.Providers?.Select(Enum.Parse<RequestCultureProvider>).ToArray()
                ?? (spec.Tag is not null ? [RequestCultureProvider.QueryString] : null)
        });
        var request = CreateRequest(spec);

        using var scope = localization.Begin(request, out var selected);
        localization.ApplyResponseHeaders(request, selected);

        selected.Name.ShouldEqual(spec.Expect);
        request.GetResponseHeader("Content-Language").ShouldEqual(spec.Expect);
        foreach (var (name, expected) in spec.ExpectHeaders ?? [])
        {
            request.GetResponseHeader(name).ShouldEqual(expected);
        }
    }

    static Dictionary<string, LocalizationCase> LoadCases()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var cases = new Dictionary<string, LocalizationCase>(StringComparer.Ordinal);
        var directory = Path.Combine(AppContext.BaseDirectory, "localization");
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            foreach (var spec in JsonSerializer.Deserialize<LocalizationCase[]>(File.ReadAllText(file), options)!)
            {
                cases.Add(spec.Id, spec);
            }
        }

        return cases.Count > 0 ? cases : throw new InvalidDataException("No localization vectors found.");
    }

    static ConformanceRequest CreateRequest(LocalizationCase spec)
    {
        var query = new Dictionary<string, string>();
        if ((spec.Tag ?? spec.Query) is { } tag)
        {
            query["ui-culture"] = tag;
        }

        var cookies = new Dictionary<string, string>();
        if (spec.Cookie is { } cookie)
        {
            cookies[".AspNetCore.Culture"] = cookie;
        }

        var request = CreateContext(spec, query);
        request.Headers = CreateHeaders(spec);
        request.Cookies = cookies;
        request.Query = query;
        request.Path = RequestPath(spec.Transport);
        request.Method = spec.Transport == "sse-control" ? "POST" : "GET";
        request.WebSockets.IsWebSocketRequest.Returns(spec.Transport == "ws");
        foreach (var (name, value) in spec.InitialHeaders ?? [])
        {
            request.SetResponseHeader(name, value);
        }

        return request;
    }

    static ConformanceRequest CreateContext(LocalizationCase spec, Dictionary<string, string> query)
    {
        if (spec.LegacyHint is not { } hint)
        {
            return new ConformanceRequest.WithQueryValues(spec.Hints ?? []);
        }

        query[ObservableQueryHttp.TransportCultureQueryStringKey] = hint;
        return new ConformanceRequest();
    }

    static string RequestPath(string? transport)
    {
        if (transport == "sse-control" || transport == "sse-control-get")
        {
            return ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute;
        }

        return transport == "sse-hub" ? ObservableQueryDemultiplexerEndpointMapper.SseRoute : "/probe";
    }

    static Dictionary<string, string> CreateHeaders(LocalizationCase spec)
    {
        var headers = new Dictionary<string, string>();
        if (spec.Header is { } header)
        {
            headers["Accept-Language"] = spec.PadHeaderToBytes is { } size ? header.PadRight(size) : header;
        }

        if (spec.Transport == "sse" || spec.Transport == "sse-control" || spec.Transport == "sse-control-get")
        {
            headers["Accept"] = "text/event-stream";
        }
        else if (spec.Transport == "upgrade-header-only")
        {
            headers["Upgrade"] = "websocket";
        }

        if (spec.CookieHeader is { } cookieHeader)
        {
            headers["Cookie"] = cookieHeader;
        }

        return headers;
    }

    sealed record LocalizationCase(
        string Id,
        string[] Languages,
        string Default,
        string Expect,
        Dictionary<string, string>? Aliases,
        string? Tag,
        string? Header,
        int? PadHeaderToBytes,
        string? Transport,
        string[]? Hints,
        string[]? Providers,
        string? Query,
        string? Cookie,
        string? CookieHeader,
        string? LegacyHint,
        Dictionary<string, string>? InitialHeaders,
        Dictionary<string, string?>? ExpectHeaders);
}
