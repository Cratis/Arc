// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Availability.for_UnavailableParts;

public class when_asking_for_a_part_with_a_guid_argument_that_is_not_a_guid : given_a_part_reading_a_row_by_a_guid_argument
{
    IReadOnlyList<UnavailablePart> _unavailable;

    async Task Because() => _unavailable = await Ask("{\"vesselId\":\"not-a-guid\"}");

    [Fact] void should_list_the_part() => _unavailable.Count.ShouldEqual(1);
}
