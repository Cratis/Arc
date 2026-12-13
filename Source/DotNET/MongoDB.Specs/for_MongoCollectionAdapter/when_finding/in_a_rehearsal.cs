// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoCollectionAdapter.when_finding;

public class in_a_rehearsal : given.an_adapter
{
    void Establish() => _overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")));

    async Task Because() => await _adapter.FindAsync(FilterDefinition<Item>.Empty, new FindOptions<Item, Item>());

    [Fact] void should_read_the_overlaid_collection() => _collection.Received(1).AggregateAsync(Arg.Any<PipelineDefinition<Item, Item>>(), Arg.Any<AggregateOptions>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_read_production_alone() => _collection.DidNotReceive().FindAsync(Arg.Any<FilterDefinition<Item>>(), Arg.Any<FindOptions<Item, Item>>(), Arg.Any<CancellationToken>());
}
