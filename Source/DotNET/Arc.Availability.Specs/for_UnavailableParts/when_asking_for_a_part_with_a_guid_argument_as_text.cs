// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Availability.for_UnavailableParts;

public class when_asking_for_a_part_with_a_guid_argument_as_text : given_a_part_reading_a_row_by_a_guid_argument
{
    IReadOnlyList<UnavailablePart> _unavailable;

    async Task Because() => _unavailable = await Ask($"{{\"vesselId\":\"{VesselId}\"}}");

    [Fact] void should_find_the_row_keyed_by_the_guid() => _unavailable.ShouldBeEmpty();
}
