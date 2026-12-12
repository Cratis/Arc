// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class with_a_branch_header : given.a_rehearsal_resolver
{
    void Establish()
    {
        InDevelopment();
        _headers[RehearsalHeaders.Branch] = "simulation";
    }

    async Task Because() => await Resolve();

    [Fact] void should_ignore_it_and_run_in_production() => _result.Context.IsProduction.ShouldBeTrue();
}
