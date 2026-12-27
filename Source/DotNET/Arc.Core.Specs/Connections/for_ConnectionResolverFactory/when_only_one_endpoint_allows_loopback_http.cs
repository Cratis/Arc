// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory;

public class when_only_one_endpoint_allows_loopback_http
{
    [Theory]
    [InlineData(false, typeof(HttpConnectionResolverEndpointMustUseHttps))]
    [InlineData(true, typeof(ConnectionResolverTokenEndpointMustUseHttps))]
    public async Task should_refuse_http_at_the_endpoint_that_did_not_opt_in(bool resolutionAllowsLoopbackHttp, Type expectedError)
    {
        var options = new ConnectionResolutionOptions();
        options.Connection.UseHttp(new("http://127.0.0.1/resolve"));
        options.Connection.Http.AllowLoopbackHttp = resolutionAllowsLoopbackHttp;
        options.Connection.Http.Authentication = new()
        {
            Type = HttpConnectionResolverAuthenticationType.ClientCredentials,
            TokenEndpoint = new("http://127.0.0.1/token"),
            AllowLoopbackHttp = !resolutionAllowsLoopbackHttp,
            ClientId = "test-client",
            ClientSecret = "test-value"
        };
        await using var services = new ServiceCollection().AddConnectionResolution().BuildServiceProvider();
        var factory = services.GetRequiredService<IConnectionResolverFactory>();

        var error = await Catch.Exception(async () => await factory.Create(options).Resolve(
            new(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string>()),
            global::Xunit.TestContext.Current.CancellationToken));

        error!.GetType().ShouldEqual(expectedError);
    }
}
