// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory.when_an_endpoint_closes_the_connection;

public class before_answering_once : given.an_endpoint_that_closes_connections
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_send_the_same_resolution_request_again(bool strict, bool reset)
    {
        var (result, error, requests) = await Resolve(strict, authenticate: false, reset ? Reset : Close, Answer(Connection));

        error.ShouldBeNull();
        result!.Database.ShouldEqual("tenant-acme");
        requests.Count.ShouldEqual(2);
        requests[1].ShouldEqual(requests[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_send_the_same_token_request_again(bool strict)
    {
        var (result, error, requests) = await Resolve(strict, authenticate: true, Close, Answer(Token), Answer(Connection));

        error.ShouldBeNull();
        result!.Database.ShouldEqual("tenant-acme");
        requests.Count.ShouldEqual(3);
        requests[1].ShouldEqual(requests[0]);
    }
}
