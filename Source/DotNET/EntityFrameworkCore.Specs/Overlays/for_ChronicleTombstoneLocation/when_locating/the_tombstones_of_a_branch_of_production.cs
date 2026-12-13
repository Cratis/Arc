// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation.when_locating;

public class the_tombstones_of_a_branch_of_production : given.a_tombstone_location
{
    void Because()
    {
        var layer = ReadModelOverlayLayer.ForBranch("hrjj3msa7y", null);
        _connectionString = ChronicleTombstoneLocation.ConnectionStringFor(PostgreSql, "acme", layer);
        _table = ChronicleTombstoneLocation.TableFor(layer, DatabaseType.PostgreSql);
    }

    [Fact] void should_read_the_namespaces_database() => Value("Database").ShouldEqual("chronicle+es+bank+acme");
    [Fact] void should_read_the_table_suffixed_with_the_branch() => _table.ShouldEqual("BranchTombstones~hrjj3msa7y");
}
