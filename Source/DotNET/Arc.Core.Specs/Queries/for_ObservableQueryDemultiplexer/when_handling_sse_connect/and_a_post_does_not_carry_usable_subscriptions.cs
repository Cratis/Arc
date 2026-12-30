// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Http;
using Body = Cratis.Arc.Queries.ObservableQueryDemultiplexer.SseStreamBody;
using Carried = Cratis.Arc.Queries.ObservableQueryDemultiplexer.InitialSseSubscription;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_a_post_does_not_carry_usable_subscriptions : given.an_observable_query_demultiplexer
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
    async Task should_refuse_a_subscription_without_a_query_name_before_opening_the_stream() =>
        await ShouldRefuse(new Body([Subscription("orders"), new Carried("customers", new ObservableQuerySubscriptionRequest(string.Empty))]), 400);

    [Fact]
    async Task should_refuse_a_stream_without_subscriptions() => await ShouldRefuse(new Body([]), 400);

    [Fact]
    async Task should_refuse_two_subscriptions_with_one_identifier() => await ShouldRefuse(new Body([Subscription("orders"), Subscription("orders")]), 400);

    [Fact]
    async Task should_refuse_more_subscriptions_than_a_stream_may_carry() =>
        await ShouldRefuse(new Body([.. Enumerable.Range(0, ObservableQueryDemultiplexer.MaximumStreamSubscriptions + 1).Select(index => Subscription($"query-{index}"))]), 413);

    [Fact]
    async Task should_refuse_a_body_that_does_not_parse_before_opening_the_stream()
    {
        var context = CreateRequest("application/json");
        context.ReadBodyAsJson(typeof(Body), Arg.Any<CancellationToken>()).Returns<object?>(_ => throw new JsonException());

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(400);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    static Carried Subscription(string queryId) => new(queryId, new ObservableQuerySubscriptionRequest("Example.Query"));

    static IHttpRequestContext CreateRequest(string? contentType)
    {
        var context = Substitute.For<IHttpRequestContext>();
        context.Method.Returns("POST");
        context.Headers.Returns(contentType is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["Content-Type"] = contentType });
        context.Query.Returns(new Dictionary<string, string>());
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        return context;
    }

    async Task ShouldRefuse(Body body, int status)
    {
        var context = CreateRequest("application/json");
        context.ReadBodyAsJson(typeof(Body), Arg.Any<CancellationToken>()).Returns(body);

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(status);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
