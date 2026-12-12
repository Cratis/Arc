// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class with_a_name_that_cannot_name_a_rehearsal : given.a_rehearsal_resolver
{
    void Establish()
    {
        InDevelopment();
        _headers[RehearsalHeaders.Rehearsal] = "Production";
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request() => _result.Refusal.ShouldEqual(RehearsalRefusal.Malformed);
}
