// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation.when_locating;

public class the_tombstones_of_a_rehearsal_whose_database_name_is_too_long : given.a_tombstone_location
{
    const string Template = "Host=localhost;Database=chronicle+es+an-event-store-with-a-rather-long-name+{namespace}";

    void Because() => _connectionString = ChronicleTombstoneLocation.ConnectionStringFor(Template, "Default", ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")));

    /// <summary>
    /// Chronicle's DatabaseName.WithSuffix: the name is clipped, followed by the first 16 hex digits of the SHA-256 of
    /// "chronicle+es+an-event-store-with-a-rather-long-name+Default~staging" and the whole suffix, 63 bytes in all.
    /// </summary>
    [Fact] void should_shorten_it_the_way_chronicle_does() => Value("Database").ShouldEqual("chronicle+es+an-event-store-with-a-rat~9aa034bdc5bf2b2d~staging");
}
