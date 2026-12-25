// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory.when_an_endpoint_closes_the_connection;

public class after_redirecting : given.an_endpoint_that_closes_connections
{
    [Theory]
    [InlineData("/moved")]
    [InlineData("/resolve")]
    public async Task should_fail_without_sending_a_request_again(string location)
    {
        var (_, error, requests) = await Resolve(strict: false, authenticate: false, RedirectTo(location), Close, Answer(Connection));

        error.ShouldBeOfExactType<HttpRequestException>();
        requests.Count.ShouldEqual(2);
    }
}
