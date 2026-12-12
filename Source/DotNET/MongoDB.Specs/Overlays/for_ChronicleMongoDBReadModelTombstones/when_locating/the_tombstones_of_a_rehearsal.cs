// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ChronicleMongoDBReadModelTombstones.when_locating;

public class the_tombstones_of_a_rehearsal : given.tombstones_of_the_bank
{
    CollectionNamespace _location;

    void Because() => _location = _tombstones.GetLocation(_readModels, ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")))!;

    [Fact] void should_read_the_rehearsals_own_event_store_database() => _location.DatabaseNamespace.DatabaseName.ShouldEqual("bank+es+Default~staging");
    [Fact] void should_read_the_unsuffixed_collection() => _location.CollectionName.ShouldEqual("branch-tombstones");
}
