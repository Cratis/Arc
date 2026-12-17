// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using Cratis.Arc.Http;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory;

[Collection(MutatesDefaultProxyCollection.Name)]
public class when_using_loopback_http_with_a_configured_proxy
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_send_the_request_directly(bool useTokenEndpoint)
    {
        var (server, port) = HttpListenerPorts.StartOnFreePort(candidatePort =>
        {
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{candidatePort}/");
            return listener;
        });
        using var listener = server;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var endpoint = new Uri($"http://127.0.0.1:{port}/");
        var proxy = Substitute.For<IWebProxy>();
        proxy.IsBypassed(Arg.Any<Uri>()).Returns(false);
        proxy.GetProxy(Arg.Any<Uri>()).Returns(new Uri("http://127.0.0.1:1/"));
        var previousProxy = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = proxy;
        try
        {
            using HttpMessageInvoker transport = new HttpClient(ConnectionResolutionHttpClient.CreateLoopbackHandler());
            await Task.WhenAll(
                useTokenEndpoint ? RequestToken(transport, endpoint, timeout.Token) : ResolveConnection(transport, endpoint, timeout.Token),
                Serve(listener, useTokenEndpoint, timeout.Token));
        }
        finally
        {
            HttpClient.DefaultProxy = previousProxy;
        }

        proxy.DidNotReceive().IsBypassed(Arg.Any<Uri>());
        proxy.DidNotReceive().GetProxy(Arg.Any<Uri>());
    }

    static Task RequestToken(HttpMessageInvoker transport, Uri endpoint, CancellationToken token) =>
        new ClientCredentialsAccessTokenProvider(transport, TimeProvider.System, transport).GetToken(
            new()
            {
                TokenEndpoint = endpoint,
                StrictTransport = true,
                AllowLoopbackHttp = true,
                ClientId = "sample-client",
                ClientSecret = "sample-value"
            },
            token).AsTask();

    static Task ResolveConnection(HttpMessageInvoker transport, Uri endpoint, CancellationToken token) =>
        new HttpConnectionResolver(new() { Endpoint = endpoint, StrictTransport = true, AllowLoopbackHttp = true }, transport, [], TimeProvider.System, transport)
            .Resolve(new(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string>()), token);

    static async Task Serve(HttpListener listener, bool useTokenEndpoint, CancellationToken token)
    {
        var request = await listener.GetContextAsync().WaitAsync(token);
        using var response = request.Response;
        if (!useTokenEndpoint)
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        var body = Encoding.UTF8.GetBytes("""{"access_token":"sample-token"}""");
        response.ContentType = "application/json";
        response.ContentLength64 = body.Length;
        await response.OutputStream.WriteAsync(body, token);
    }
}
