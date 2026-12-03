// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory;

public class when_an_endpoint_responds_with_a_redirect
{
    [Theory]
    [InlineData(false, typeof(ConnectionResolutionFailed))]
    [InlineData(true, typeof(ConnectionResolverAccessTokenRequestFailed))]
    public async Task should_refuse_the_redirect(bool useTokenEndpoint, Type expectedError)
    {
        var (server, port) = HttpListenerPorts.StartOnFreePort(candidatePort =>
        {
            var httpListener = new HttpListener();
            httpListener.Prefixes.Add($"http://127.0.0.1:{candidatePort}/");
            return httpListener;
        });
        using var listener = server;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var endpoint = new Uri($"http://127.0.0.1:{port}/resolve");
        var options = CreateOptions(endpoint, useTokenEndpoint);
        await using var services = new ServiceCollection().BuildServiceProvider();
        var resolver = new ConnectionResolverFactory(services).Create(options);
        var resolution = Catch.Exception(async () => await resolver.Resolve(
            new ConnectionRequest(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string>()),
            cancellation.Token));

        var request = await listener.GetContextAsync().WaitAsync(cancellation.Token);
        request.Response.StatusCode = (int)HttpStatusCode.TemporaryRedirect;
        request.Response.RedirectLocation = "/done";
        request.Response.Close();

        // If redirects are followed, complete the second request so the spec fails immediately rather than timing out.
        var nextRequest = listener.GetContextAsync();
        if (await Task.WhenAny(resolution, nextRequest).WaitAsync(cancellation.Token) == nextRequest)
        {
            (await nextRequest).Response.Close();
        }

        var error = await resolution.WaitAsync(cancellation.Token);
        error!.GetType().ShouldEqual(expectedError);
        nextRequest.IsCompletedSuccessfully.ShouldBeFalse();
    }

    static ConnectionResolutionOptions CreateOptions(Uri endpoint, bool useTokenEndpoint)
    {
        var options = new ConnectionResolutionOptions();
        options.Connection.UseHttp(endpoint);
        options.Connection.Http.StrictTransport = true;
        options.Connection.Http.AllowLoopbackHttp = true;
        if (useTokenEndpoint)
        {
            options.Connection.Http.Authentication = new()
            {
                Type = HttpConnectionResolverAuthenticationType.ClientCredentials,
                TokenEndpoint = endpoint,
                StrictTransport = true,
                AllowLoopbackHttp = true,
                ClientId = "test-client",
                ClientSecret = "test-value"
            };
        }

        return options;
    }
}
