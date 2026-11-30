// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_HttpConnectionResolver;

public class when_creating_with_a_disallowed_endpoint
{
    [Theory]
    [InlineData("http://platform.example/connections", false)]
    [InlineData("http://localhost/connections", false)]
    [InlineData("http://localhost.example/connections", true)]
    [InlineData("ftp://localhost/connections", true)]
    [InlineData("/connections", true)]
    public void should_reject_the_endpoint(string endpoint, bool allowLoopbackHttp)
    {
        var options = new HttpConnectionResolverOptions
        {
            Endpoint = new(endpoint, UriKind.RelativeOrAbsolute),
            AllowLoopbackHttp = allowLoopbackHttp
        };
        using var httpClient = new HttpClient();

        var error = Catch.Exception(() => _ = new HttpConnectionResolver(options, httpClient));

        error.ShouldBeOfExactType<HttpConnectionResolverEndpointMustUseHttps>();
    }
}
