// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ObservedCollections;

public class when_observing_a_branch_of_a_rehearsal : Specification
{
    ObservedCollections _observed;

    void Establish()
    {
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.CollectionNamespace.Returns(new CollectionNamespace("bank", "accounts"));
        var options = Substitute.For<IOptionsMonitor<MongoDBOptions>>();
        options.CurrentValue.Returns(new MongoDBOptions { Database = "bank" });
        var tenants = Substitute.For<ITenantIdAccessor>();
        tenants.Current.Returns(TenantId.Default);
        var tombstones = new ChronicleMongoDBReadModelTombstones(options, tenants);
        _observed = ObservedCollections.For(collection, ReadModelOverlay.ForBranch("simulation-1", new RehearsalName("Staging"), null), tombstones);
    }

    [Fact] void should_watch_the_branch_the_rehearsal_and_production() =>
        _observed.InDatabase.Select(_ => _.CollectionName).ShouldContainOnly(["accounts~staging~hrjj3msa7y", "accounts~staging", "accounts"]);

    [Fact] void should_watch_the_tombstones_of_the_branch_and_the_rehearsal_in_the_rehearsals_database() =>
        _observed.Tombstones.Select(_ => _.FullName).ShouldContainOnly(
        [
            "bank+es+Default~staging.branch-tombstones~hrjj3msa7y",
            "bank+es+Default~staging.branch-tombstones"
        ]);
}
