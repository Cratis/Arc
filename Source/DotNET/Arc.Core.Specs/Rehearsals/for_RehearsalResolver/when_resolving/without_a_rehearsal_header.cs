// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class without_a_rehearsal_header : given.a_rehearsal_resolver
{
    async Task Because() => await Resolve();

    [Fact] void should_run_in_production() => _result.Context.IsProduction.ShouldBeTrue();
    [Fact] void should_not_be_refused() => _result.IsRefused.ShouldBeFalse();
    [Fact] void should_trust_nothing_special() => _result.Context.Trust.ShouldEqual(RehearsalTrust.Default);
}
