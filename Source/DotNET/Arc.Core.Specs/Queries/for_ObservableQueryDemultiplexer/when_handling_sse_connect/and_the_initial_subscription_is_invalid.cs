// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Text;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_the_initial_subscription_is_invalid : given.an_observable_query_demultiplexer
{
    [Theory]
    [InlineData("%%", false)]
    [InlineData("{", true)]
    [InlineData("null", true)]
    [InlineData("""{"request":{"queryName":"Example.Query"}}""", true)]
    [InlineData("""{"queryId":"query","request":{}}""", true)]
    [InlineData("""{"queryId":"query","request":{"queryName":"Example.Query"},"revision":0}""", true)]
    async Task should_reject_malformed_subscriptions_before_opening_the_stream(string value, bool encode)
    {
        var context = CreateRequest(encode ? Base64Url.EncodeToString(Encoding.UTF8.GetBytes(value)) : value);

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(400);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    async Task should_reject_a_subscription_over_eight_kibibytes_before_opening_the_stream()
    {
        var context = CreateRequest(new string('a', 8193));

        await _hub.HandleSSEConnection(context);

        context.Received(1).SetStatusCode(414);
        await context.DidNotReceive().Write(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    static IHttpRequestContext CreateRequest(string encoded)
    {
        var context = Substitute.For<IHttpRequestContext>();
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(new CancellationToken(true));
        context.Query.Returns(new Dictionary<string, string> { ["subscribe"] = encoded });
        return context;
    }
}
