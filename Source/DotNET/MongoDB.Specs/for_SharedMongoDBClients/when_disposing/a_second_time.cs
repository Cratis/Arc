// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class a_second_time : given.shared_clients
{
    void Establish() => _clients.Dispose();

    void Because() => _clients.Dispose();

    [Fact] void should_not_close_a_client_again() => _first.Received(1).Dispose();
}
