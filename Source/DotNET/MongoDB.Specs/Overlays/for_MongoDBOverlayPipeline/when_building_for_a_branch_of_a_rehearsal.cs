// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayPipeline;

public class when_building_for_a_branch_of_a_rehearsal : Specification
{
    IReadOnlyList<BsonDocument> _stages;

    void Because() => _stages = MongoDBOverlayPipeline.For(
        "accounts",
        ReadModelOverlay.ForBranch("simulation-1", new RehearsalName("Staging"), null),
        [[new BsonString("removed-in-branch")], [new BsonString("removed-in-rehearsal")]]);

    [Fact] void should_drop_what_either_layer_removed_from_production() => _stages[0].ShouldEqual(BsonDocument.Parse("{ $match: { _id: { $nin: ['removed-in-branch', 'removed-in-rehearsal'] } } }"));

    [Fact]
    void should_read_the_branch_as_it_is() => _stages[2].ShouldEqual(BsonDocument.Parse(
        $"{{ $unionWith: {{ coll: 'accounts~staging~hrjj3msa7y', pipeline: [ {{ $set: {{ {MongoDBOverlayPipeline.LayerField}: 0 }} }} ] }} }}"));

    [Fact]
    void should_drop_what_the_branch_removed_from_the_rehearsal() => _stages[3].ShouldEqual(BsonDocument.Parse(
        $"{{ $unionWith: {{ coll: 'accounts~staging', pipeline: [ {{ $match: {{ _id: {{ $nin: ['removed-in-branch'] }} }} }}, {{ $set: {{ {MongoDBOverlayPipeline.LayerField}: 1 }} }} ] }} }}"));
}
