// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Tenancy;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ChronicleMongoDBReadModelTombstones.given;

public class tombstones_of_the_bank : Specification
{
    protected ChronicleMongoDBReadModelTombstones _tombstones;
    protected ITenantIdAccessor _tenants;
    protected IMongoDatabase _readModels;

    void Establish()
    {
        var options = Substitute.For<IOptionsMonitor<MongoDBOptions>>();
        options.CurrentValue.Returns(new MongoDBOptions { Database = "bank" });
        _tenants = Substitute.For<ITenantIdAccessor>();
        _tenants.Current.Returns(TenantId.Default);
        _readModels = Substitute.For<IMongoDatabase>();
        _tombstones = new(options, _tenants);
    }
}
