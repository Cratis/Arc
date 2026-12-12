// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation.when_locating;

public class the_tombstones_of_a_rehearsal_in_sqlite : given.a_tombstone_location
{
    void Because() => _connectionString = ChronicleTombstoneLocation.ConnectionStringFor(
        "Data Source=data/chronicle+es+bank+{namespace}.db",
        "Default",
        ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")));

    [Fact] void should_read_the_rehearsals_own_file() => Value("Data Source").ShouldEqual(Path.Combine("data", "chronicle+es+bank+Default~staging.db"));
}
