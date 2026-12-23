// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Arc.Connections.for_ResendOnClosedConnectionHandler;

public class when_the_request_must_not_be_sent_again : Specification
{
    [Theory]
    [InlineData(HttpRequestError.NameResolutionError)]
    [InlineData(HttpRequestError.ConnectionError)]
    [InlineData(HttpRequestError.SecureConnectionError)]
    [InlineData(HttpRequestError.ProxyTunnelError)]
    [InlineData(HttpRequestError.Unknown)]
    public async Task should_send_once_when_the_failure_is_not_a_closed_connection(HttpRequestError error)
    {
        using var inner = new CountingHandler(() => throw new HttpRequestException(error));
        using var transport = new HttpMessageInvoker(new ResendOnClosedConnectionHandler(inner));

        var thrown = await Catch.Exception(async () => await Send(transport, CancellationToken.None));

        thrown.ShouldBeOfExactType<HttpRequestException>();
        inner.Count.ShouldEqual(1);
    }

    [Fact]
    public async Task should_send_once_when_the_endpoint_answers_with_an_error()
    {
        using var inner = new CountingHandler(() => new(HttpStatusCode.ServiceUnavailable));
        using var transport = new HttpMessageInvoker(new ResendOnClosedConnectionHandler(inner));

        using var response = await Send(transport, CancellationToken.None);

        response.StatusCode.ShouldEqual(HttpStatusCode.ServiceUnavailable);
        inner.Count.ShouldEqual(1);
    }

    [Fact]
    public async Task should_send_once_when_the_caller_has_cancelled()
    {
        using var cancellation = new CancellationTokenSource();
        using var inner = new CountingHandler(() =>
        {
            cancellation.Cancel();
            throw new HttpRequestException(HttpRequestError.ResponseEnded);
        });
        using var transport = new HttpMessageInvoker(new ResendOnClosedConnectionHandler(inner));

        await Catch.Exception(async () => await Send(transport, cancellation.Token));

        inner.Count.ShouldEqual(1);
    }

    static async Task<HttpResponseMessage> Send(HttpMessageInvoker transport, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://resolver.example.com/resolve");
        return await transport.SendAsync(request, cancellationToken);
    }

    sealed class CountingHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public int Count { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            return Task.FromResult(answer());
        }
    }
}
