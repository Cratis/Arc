// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients;

public class when_creating_a_client_after_disposal : given.shared_clients
{
    Exception _exception;
    bool _created;

    void Establish() => _clients.Dispose();

    void Because() => _exception = Catch.Exception(() => _clients.Create(() =>
    {
        _created = true;
        return _first;
    }));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_create_the_client() => _created.ShouldBeFalse();
}
