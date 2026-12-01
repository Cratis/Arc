// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory;

public class when_connecting_loopback_http_to_a_non_loopback_address
{
    [Theory]
    [InlineData("192.0.2.1")]
    [InlineData("2001:db8::1")]
    public async Task should_refuse_the_connection(string host)
    {
        using var handler = ConnectionResolutionHttpClient.CreateLoopbackHandler();
        using var client = new HttpClient(handler);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var error = await Catch.Exception(async () => await client.GetAsync(new Uri($"http://{(host.Contains(':') ? $"[{host}]" : host)}/"), timeout.Token));

        error.ShouldBeOfExactType<HttpRequestException>();
        error.InnerException.ShouldBeOfExactType<InvalidOperationException>();
    }
}
