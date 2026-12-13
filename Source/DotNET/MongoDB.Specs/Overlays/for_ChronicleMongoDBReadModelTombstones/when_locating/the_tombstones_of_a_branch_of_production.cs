// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ChronicleMongoDBReadModelTombstones.when_locating;

public class the_tombstones_of_a_branch_of_production : given.tombstones_of_the_bank
{
    CollectionNamespace _location;

    void Because() => _location = _tombstones.GetLocation(_readModels, ReadModelOverlayLayer.ForBranch("hrjj3msa7y", null))!;

    [Fact] void should_read_productions_event_store_database() => _location.DatabaseNamespace.DatabaseName.ShouldEqual("bank+es+Default");
    [Fact] void should_read_the_collection_suffixed_with_the_branch() => _location.CollectionName.ShouldEqual("branch-tombstones~hrjj3msa7y");
}
