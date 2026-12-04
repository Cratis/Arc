// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Localization.for_RequestLocalization.given;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Localization.for_RequestLocalization;

public class when_running_the_shared_vectors
{
    /// <summary>
    /// Categories of the shared specification that this runner executes.
    /// </summary>
    static readonly string[] _executedCategories = ["tag", "accept-language", "stream", "cookie", "response-headers"];

    /// <summary>
    /// Categories this runner deliberately does not execute: .NET has no reader for the frontend's <c>localization.json</c>,
    /// no message catalog runtime and no catalog packs. Remove an entry in the same change that adds its implementation.
    /// </summary>
    static readonly string[] _skippedCategories = ["policy", "catalog", "message", "pack-manifest"];

    static readonly Dictionary<string, LocalizationCase> _cases = LoadCases();

    public static TheoryData<string> Cases() => new(_cases.Keys);

    public static TheoryData<string> SkippedCategories() => new(_skippedCategories);

    [Theory]
    [MemberData(nameof(SkippedCategories))]
    public void should_not_execute_a_category_without_an_implementation(string category) =>
        Assert.Skip($"The {category} category has no .NET implementation.");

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
        var counts = _executedCategories.Concat(_skippedCategories).ToDictionary(category => category, _ => 0, StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var directory = Path.Combine(AppContext.BaseDirectory, "localization");
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            foreach (var element in JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(file), options)!)
            {
                var id = element.GetProperty("id").GetString()!;
                var category = element.GetProperty("category").GetString()!;
                if (!counts.TryGetValue(category, out var count))
                {
                    throw new InvalidDataException($"{file}: case {id} has category {category}, which is neither executed nor skipped.");
                }

                if (!ids.Add(id))
                {
                    throw new InvalidDataException($"{file}: duplicate case ID {id}.");
                }

                counts[category] = count + 1;
                if (_executedCategories.Contains(category))
                {
                    cases.Add(id, element.Deserialize<LocalizationCase>(options)!);
                }
            }
        }

        var empty = counts.Where(category => category.Value == 0).Select(category => category.Key).ToArray();
        return empty.Length == 0 ? cases : throw new InvalidDataException($"No localization vectors found for: {string.Join(", ", empty)}.");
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
