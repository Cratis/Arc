// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoCollectionAdapter.when_finding;

public class in_production : given.an_adapter
{
    void Establish() => _overlays.Current.Returns(ReadModelOverlay.Production);

    async Task Because() => await _adapter.FindAsync(FilterDefinition<Item>.Empty, new FindOptions<Item, Item>());

    [Fact] void should_read_production_directly() => _collection.Received(1).FindAsync(Arg.Any<FilterDefinition<Item>>(), Arg.Any<FindOptions<Item, Item>>(), Arg.Any<CancellationToken>());
}
