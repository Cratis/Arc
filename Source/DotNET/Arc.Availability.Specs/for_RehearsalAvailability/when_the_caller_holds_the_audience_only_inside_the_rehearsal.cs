// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;

namespace Cratis.Arc.Availability.for_RehearsalAvailability;

/// <summary>
/// The rehearsal grants Plus in its own preset and the operator granted Plus at the rehearsal level: neither may make the
/// rehearsal available to itself, since the caller's audiences are evaluated as in production.
/// </summary>
public class when_the_caller_holds_the_audience_only_inside_the_rehearsal : given.a_rehearsal_available_for_plus
{
    async Task Establish() => await _audiences.Grant(AudienceLevel.Rehearsal, "Staging", "Plus");

    async Task Because() => await Decide();

    [Fact] void should_not_be_available() => _available.ShouldBeFalse();
}
