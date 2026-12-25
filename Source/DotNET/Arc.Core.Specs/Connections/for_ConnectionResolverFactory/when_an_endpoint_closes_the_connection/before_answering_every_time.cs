// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory.when_an_endpoint_closes_the_connection;

public class before_answering_every_time : given.an_endpoint_that_closes_connections
{
    Exception? _error;
    IReadOnlyList<string> _requests;

    async Task Because() => (_, _error, _requests) = await Resolve(strict: true, authenticate: false, Close);

    [Fact] void should_fail() => _error.ShouldBeOfExactType<HttpRequestException>();
    [Fact] void should_send_the_request_only_twice() => _requests.Count.ShouldEqual(2);
}
