// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Http;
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
        request.Received(1).SetResponseHeader("Content-Language", spec.Expect);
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

    static IHttpRequestContext CreateRequest(LocalizationCase spec)
    {
        var request = Substitute.For<IHttpRequestContext, ICanReadQueryValues>();
        request.Method.Returns(spec.Transport == "sse-control" ? "POST" : "GET");
        request.Path.Returns(spec.Transport == "sse-control" ? ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute : "/probe");
        request.WebSockets.IsWebSocketRequest.Returns(spec.Transport == "ws");
        ((ICanReadQueryValues)request).GetQueryValues(ObservableQueryHttp.TransportCultureQueryStringKey).Returns(spec.Hints ?? []);

        var headers = new Dictionary<string, string>();
        if (spec.Header is { } header)
        {
            headers["Accept-Language"] = spec.PadHeaderToBytes is { } size ? header.PadRight(size) : header;
        }

        if (spec.Transport == "sse" || spec.Transport == "sse-control")
        {
            headers["Accept"] = "text/event-stream";
        }
        else if (spec.Transport == "upgrade-header-only")
        {
            headers["Upgrade"] = "websocket";
        }

        request.Headers.Returns(headers);
        request.Query.Returns((spec.Tag ?? spec.Query) is { } tag ? new Dictionary<string, string> { ["ui-culture"] = tag } : new Dictionary<string, string>());
        request.Cookies.Returns(spec.Cookie is { } cookie ? new Dictionary<string, string> { [".AspNetCore.Culture"] = cookie } : new Dictionary<string, string>());
        return request;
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
        string? Cookie);
}
