// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions;

public class when_the_resolver_fails_with_any_exception : given.a_resolution_scope
{
    Exception _thrown;
    Exception _faulted;

    async Task Because()
    {
        _recorder.Behaviour = (_, _) => throw new ArgumentException("secret detail");
        _thrown = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("a")), _declaration));
        _recorder.Behaviour = (_, _) => ValueTask.FromException<Cratis.Chronicle.ReadModels.ReadModelKey?>(new InvalidLookUpBy(typeof(Probe), "secret detail"));
        _faulted = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("b")), _declaration));
    }

    [Fact] void should_deny_a_synchronous_failure() => _thrown.ShouldBeOfExactType<ReadModelKeyResolutionDenied>();
    [Fact] void should_deny_a_faulted_result_even_when_it_looks_like_a_configuration_error() => _faulted.ShouldBeOfExactType<ReadModelKeyResolutionDenied>();
    [Fact] void should_not_disclose_the_failure() => (_thrown.Message + _faulted.Message).ShouldNotContain("secret detail");
}
