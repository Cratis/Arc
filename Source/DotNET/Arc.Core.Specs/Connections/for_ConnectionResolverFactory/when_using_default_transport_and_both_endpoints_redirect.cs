// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory;

public class when_using_default_transport_and_both_endpoints_redirect : Specification
{
    HttpListener _listener;
    ConnectionResolutionOptions _options;
    ResolvedConnection _result;

    void Establish()
    {
        var (listener, port) = HttpListenerPorts.StartOnFreePort(candidatePort =>
        {
            var server = new HttpListener();
            server.Prefixes.Add($"http://127.0.0.1:{candidatePort}/");
            return server;
        });
        _listener = listener;
        _options = new();
        _options.Connection.UseHttp(new($"http://127.0.0.1:{port}/resolve"));
        _options.Connection.Http.Authentication = new()
        {
            Type = HttpConnectionResolverAuthenticationType.ClientCredentials,
            TokenEndpoint = new($"http://127.0.0.1:{port}/token"),
            ClientId = "test-client",
            ClientSecret = "test-value"
        };
    }

    async Task Because()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var services = new ServiceCollection().BuildServiceProvider();
        var resolver = new ConnectionResolverFactory(services).Create(_options);
        var resolution = resolver.Resolve(
            new(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string>()),
            timeout.Token);
        await Task.WhenAll(resolution, Serve(timeout.Token));
        _result = await resolution;
    }

    [Fact] void should_resolve_the_connection_after_following_both_redirects() => _result.Database.ShouldEqual("tenant-acme");

    void Destroy() => ((IDisposable)_listener).Dispose();

    async Task Serve(CancellationToken cancellationToken)
    {
        for (var i = 0; i < 4; i++)
        {
            var request = await _listener.GetContextAsync().WaitAsync(cancellationToken);
            using var response = request.Response;

            // Disposing the response closes the connection, so the client must not be told that it can reuse it.
            response.KeepAlive = false;
            var path = request.Request.Url!.AbsolutePath;
            if (path.Equals("/token", StringComparison.Ordinal) || path.Equals("/resolve", StringComparison.Ordinal))
            {
                response.StatusCode = (int)HttpStatusCode.TemporaryRedirect;
                response.RedirectLocation = path + "-result";
                continue;
            }

            var body = Encoding.UTF8.GetBytes(path.Equals("/token-result", StringComparison.Ordinal)
                ? """{"access_token":"the-token"}"""
                : """{"database":"tenant-acme"}""");
            response.ContentType = "application/json";
            response.ContentLength64 = body.Length;
            await response.OutputStream.WriteAsync(body, cancellationToken);
        }
    }
}
