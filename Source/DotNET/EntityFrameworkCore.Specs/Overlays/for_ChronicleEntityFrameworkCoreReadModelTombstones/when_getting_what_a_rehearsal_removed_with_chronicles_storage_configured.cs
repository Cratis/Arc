// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleEntityFrameworkCoreReadModelTombstones;

public class when_getting_what_a_rehearsal_removed_with_chronicles_storage_configured : given.chronicle_databases_in_sqlite
{
    IReadOnlyCollection<string> _removed;

    void Establish()
    {
        var options = Substitute.For<IOptionsMonitor<EntityFrameworkCoreOptions>>();
        options.CurrentValue.Returns(new EntityFrameworkCoreOptions());
        var tenants = Substitute.For<ITenantIdAccessor>();
        tenants.Current.Returns(TenantId.Default);
        var chronicle = new ChronicleStorageConfiguration("bank", $"Data Source={Path.Combine(_directory, "chronicle.db")}");
        _tombstones = new(options, tenants, chronicle);
        RecordTombstone("chronicle+es+bank+Default~staging.db", "BranchTombstones", "staging", "a2");
    }

    async Task Because() => _removed = await _tombstones.GetRemoved(_readModels, ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "Accounts");

    [Fact] void should_read_them_where_chronicle_keeps_them() => _removed.ShouldContainOnly(["a2"]);
}
