// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;

namespace Cratis.Arc.Availability.for_RehearsalAvailability;

public class when_the_caller_holds_the_audience_through_its_tenant : given.a_rehearsal_available_for_plus
{
    async Task Establish() => await _audiences.Grant(AudienceLevel.Tenant, "acme", "Plus");

    async Task Because() => await Decide();

    [Fact] void should_be_available() => _available.ShouldBeTrue();
}
