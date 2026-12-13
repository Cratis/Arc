// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayPipeline;

public class when_building_for_a_rehearsal : Specification
{
    IReadOnlyList<BsonDocument> _stages;

    void Because() => _stages = MongoDBOverlayPipeline.For(
        "accounts",
        ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")),
        [[new BsonString("removed-account")]]);

    [Fact] void should_drop_what_the_rehearsal_removed_from_production_first() => _stages[0].ShouldEqual(BsonDocument.Parse("{ $match: { _id: { $nin: ['removed-account'] } } }"));
    [Fact] void should_mark_production_as_the_farthest_layer() => _stages[1].ShouldEqual(BsonDocument.Parse($"{{ $set: {{ {MongoDBOverlayPipeline.LayerField}: 1 }} }}"));
    [Fact] void should_union_the_rehearsal_collection_as_the_nearest_layer() => _stages[2].ShouldEqual(BsonDocument.Parse($"{{ $unionWith: {{ coll: 'accounts~staging', pipeline: [ {{ $set: {{ {MongoDBOverlayPipeline.LayerField}: 0 }} }} ] }} }}"));
    [Fact] void should_keep_the_nearest_layer_of_each_document() => _stages[4].ShouldEqual(BsonDocument.Parse("{ $group: { _id: '$_id', __cratisOverlayDocument: { $first: '$$ROOT' } } }"));
    [Fact] void should_sort_each_document_nearest_layer_first_before_grouping() => _stages[3].ShouldEqual(BsonDocument.Parse($"{{ $sort: {{ _id: 1, {MongoDBOverlayPipeline.LayerField}: 1 }} }}"));
    [Fact] void should_end_with_the_documents_as_they_are_stored() => _stages[^1].ShouldEqual(BsonDocument.Parse($"{{ $unset: '{MongoDBOverlayPipeline.LayerField}' }}"));
}
