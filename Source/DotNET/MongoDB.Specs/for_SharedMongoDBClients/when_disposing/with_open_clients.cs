// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class with_open_clients : given.shared_clients
{
    void Because() => _clients.Dispose();

    [Fact] void should_close_the_first_client() => _first.Received(1).Dispose();
    [Fact] void should_close_the_second_client() => _second.Received(1).Dispose();
}
