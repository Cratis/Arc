// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions;

public class when_authorization_was_not_granted : given.a_resolution_scope
{
    Exception _failure;

    async Task Because() => _failure = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("a"), authorized: false), _declaration));

    [Fact] void should_deny() => _failure.ShouldBeOfExactType<ReadModelKeyResolutionDenied>();
    [Fact] void should_never_invoke_the_resolver() => _recorder.Invocations.ShouldEqual(0);
}
