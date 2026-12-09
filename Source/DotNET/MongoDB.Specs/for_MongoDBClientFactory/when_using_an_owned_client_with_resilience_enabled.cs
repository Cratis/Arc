// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory;

public class when_using_an_owned_client_with_resilience_enabled : given.a_factory_over_a_native_client
{
    Task _insert;

    void Establish() => _nativeCollection.InsertOneAsync(Arg.Any<given.Document>(), Arg.Any<InsertOneOptions>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(_collectionNotFound));

    async Task Because()
    {
        using var client = _factory.CreateOwned(_settings);
        _insert = client.GetDatabase("db").GetCollection<given.Document>("docs").InsertOneAsync(new given.Document(Guid.NewGuid()));
        await CompleteWithinDeadline(_insert);
    }

    [Fact] void should_apply_collection_resilience() => _insert.IsCompletedSuccessfully.ShouldBeTrue();
}
