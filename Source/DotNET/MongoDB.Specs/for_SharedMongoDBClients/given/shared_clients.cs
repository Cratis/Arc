// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.given;

public class shared_clients : Specification
{
    private protected SharedMongoDBClients _clients;
    protected IMongoClient _first;
    protected IMongoClient _second;

    void Establish()
    {
        _first = Substitute.For<IMongoClient>();
        _second = Substitute.For<IMongoClient>();
        _clients = new(NullLogger<MongoDBClientFactory>.Instance) { CloseTimeout = TimeSpan.FromSeconds(1) };
        _clients.Create(() => _first);
        _clients.Create(() => _second);
    }
}
