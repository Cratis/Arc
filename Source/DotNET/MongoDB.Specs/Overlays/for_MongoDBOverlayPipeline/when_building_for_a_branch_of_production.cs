// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayPipeline;

public class when_building_for_a_branch_of_production : Specification
{
    IReadOnlyList<BsonDocument> _stages;

    void Because() => _stages = MongoDBOverlayPipeline.For("accounts", ReadModelOverlay.ForBranch("simulation-1", null, 42), [[]]);

    [Fact]
    void should_read_production_as_it_was_at_the_fork_point() => _stages[0].ShouldEqual(BsonDocument.Parse(
        "{ $match: { $or: [ { __lastHandledEventSequenceNumber: { $exists: false } }, { __lastHandledEventSequenceNumber: { $lte: NumberLong(42) } } ] } }"));

    [Fact] void should_union_the_branch_collection() => _stages[2]["$unionWith"]["coll"].AsString.ShouldEqual("accounts~hrjj3msa7y");
}
