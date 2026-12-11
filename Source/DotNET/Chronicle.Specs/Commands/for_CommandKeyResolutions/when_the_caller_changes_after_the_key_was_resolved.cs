// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions;

public class when_the_caller_changes_after_the_key_was_resolved : given.a_resolution_scope
{
    CommandContext _context;
    Exception _failure;

    async Task Because()
    {
        _context = ContextFor(new("a"));
        await CommandKeyResolutions.ResolveAsync(_context, _declaration);
        _principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "someone-else")], "test"));
        _failure = Catch.Exception(() => CommandKeyResolutions.TryGetResolved(_context, _declaration, out _));
    }

    [Fact] void should_refuse_to_consume_the_cached_key() => _failure.ShouldBeOfExactType<ReadModelKeyResolutionDenied>();
}
