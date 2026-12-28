// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class with_a_client_that_fails_to_close : given.shared_clients
{
    Exception _exception;

    void Establish() => _first.When(_ => _.Dispose()).Do(_ => throw new InvalidOperationException("Cannot close"));

    void Because() => _exception = Catch.Exception(_clients.Dispose);

    [Fact] void should_not_fail() => _exception.ShouldBeNull();
    [Fact] void should_close_the_other_client() => _second.Received(1).Dispose();
}
