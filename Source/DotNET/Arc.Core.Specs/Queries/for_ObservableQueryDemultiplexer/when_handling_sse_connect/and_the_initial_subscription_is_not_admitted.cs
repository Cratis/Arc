// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Text;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

[PerFactSpecificationLifecycle]
public class and_the_initial_subscription_is_not_admitted : given.an_observable_query_demultiplexer
{
    const string Body = """{"queryId":"query","revision":1,"request":{"queryName":"Example.Query"}}""";

    [Theory]
    [InlineData(false, "https://evil.example", null, 400)]
    [InlineData(true, "https://evil.example", null, 403)]
    [InlineData(true, null, "cross-site", 403)]
    async Task should_refuse_before_any_query_runs(bool enabled, string? origin, string? fetchSite, int status)
    {
        _arcOptions.Value.Query.SingleRequestSubscribe = enabled;
        var context = CreateRequest(origin, fetchSite);

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(status);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _queryPipeline.DidNotReceive().Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    async Task should_refuse_a_listed_origin_check_when_the_origin_is_not_listed()
    {
        _arcOptions.Value.Query.AllowedWebSocketOrigins = ["https://app.example.com"];
        var context = CreateRequest("https://evil.example", null);

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(403);
    }

    static IHttpRequestContext CreateRequest(string? origin, string? fetchSite)
    {
        var headers = new Dictionary<string, string> { ["Host"] = "app.example.com" };
        if (origin is not null) headers["Origin"] = origin;
        if (fetchSite is not null) headers["Sec-Fetch-Site"] = fetchSite;

        var context = Substitute.For<IHttpRequestContext>();
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(new CancellationToken(true));
        context.Headers.Returns(headers);
        context.Query.Returns(new Dictionary<string, string> { ["subscribe"] = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(Body)) });
        return context;
    }
}
