// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ChronicleMongoDBReadModelTombstones.when_locating;

public class the_tombstones_of_a_branch_of_a_rehearsal : given.tombstones_of_the_bank
{
    CollectionNamespace _location;

    void Establish() => _tenants.Current.Returns(new TenantId("acme"));

    void Because() => _location = _tombstones.GetLocation(_readModels, ReadModelOverlayLayer.ForBranch("hrjj3msa7y", new RehearsalName("Staging")))!;

    [Fact] void should_read_the_rehearsals_event_store_database() => _location.DatabaseNamespace.DatabaseName.ShouldEqual("bank+es+acme~staging");
    [Fact] void should_read_the_collection_suffixed_with_the_branch_alone() => _location.CollectionName.ShouldEqual("branch-tombstones~hrjj3msa7y");
}
