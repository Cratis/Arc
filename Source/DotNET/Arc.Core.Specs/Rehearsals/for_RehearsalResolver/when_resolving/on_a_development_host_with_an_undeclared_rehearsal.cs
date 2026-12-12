// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class on_a_development_host_with_an_undeclared_rehearsal : given.a_rehearsal_resolver
{
    void Establish()
    {
        InDevelopment();
        _headers[RehearsalHeaders.Rehearsal] = "Demo";
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request() => _result.Refusal.ShouldEqual(RehearsalRefusal.Undeclared);
}
