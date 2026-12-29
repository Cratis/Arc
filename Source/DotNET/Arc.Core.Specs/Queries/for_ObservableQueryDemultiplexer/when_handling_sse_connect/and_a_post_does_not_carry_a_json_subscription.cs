// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_a_post_does_not_carry_a_json_subscription : given.an_observable_query_demultiplexer
{
    [Theory]
    [InlineData(null)]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    async Task should_refuse_a_body_that_is_not_json_before_opening_the_stream(string? contentType)
    {
        var context = CreateRequest(contentType);

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(415);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    async Task should_refuse_a_subscription_without_a_query_name_before_opening_the_stream()
    {
        var context = CreateRequest("application/json");
        context.ReadBodyAsJson(typeof(ObservableQueryDemultiplexer.InitialSseSubscription), Arg.Any<CancellationToken>())
            .Returns(new ObservableQueryDemultiplexer.InitialSseSubscription("query", new ObservableQuerySubscriptionRequest(string.Empty), null));

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(400);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    async Task should_refuse_a_body_that_does_not_parse_before_opening_the_stream()
    {
        var context = CreateRequest("application/json");
        context.ReadBodyAsJson(typeof(ObservableQueryDemultiplexer.InitialSseSubscription), Arg.Any<CancellationToken>())
            .Returns<object?>(_ => throw new JsonException());

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(400);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    static IHttpRequestContext CreateRequest(string? contentType)
    {
        var context = Substitute.For<IHttpRequestContext>();
        context.Method.Returns("POST");
        context.Headers.Returns(contentType is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["Content-Type"] = contentType });
        context.Query.Returns(new Dictionary<string, string>());
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        return context;
    }
}
