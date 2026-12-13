// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation.when_locating;

public class the_tombstones_of_a_rehearsal : given.a_tombstone_location
{
    void Because()
    {
        var layer = ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging"));
        _connectionString = ChronicleTombstoneLocation.ConnectionStringFor(PostgreSql, "Default", layer);
        _table = ChronicleTombstoneLocation.TableFor(layer, DatabaseType.PostgreSql);
    }

    [Fact] void should_read_the_rehearsals_own_database() => Value("Database").ShouldEqual("chronicle+es+bank+Default~staging");
    [Fact] void should_keep_the_rest_of_the_connection_string() => Value("Host").ShouldEqual("localhost");
    [Fact] void should_read_the_unsuffixed_table() => _table.ShouldEqual("BranchTombstones");
}
