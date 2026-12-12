// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class on_a_development_host_with_a_rehearsal_header : given.a_rehearsal_resolver
{
    void Establish()
    {
        InDevelopment();
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
        _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_the_rehearsal() => _result.Context.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_trust_the_development_host() => _result.Context.Trust.ShouldEqual(RehearsalTrust.Development);
    [Fact] void should_allow_widening() => _result.Context.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Widen);
    [Fact] void should_keep_the_overrides() => _result.Context.AvailabilityOverrides.ShouldEqual("v1.0123456789abcdef.AQ");
}
