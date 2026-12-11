// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1849 // Cancelling synchronously from a resolver stand-in is the scenario.

namespace Cratis.Arc.Chronicle.Commands.for_CommandKeyResolutions;

public class when_the_command_is_cancelled : given.a_resolution_scope
{
    Exception _before;
    Exception _after;
    Exception _afterBeingUnrelatedFailure;
    int _invocationsBefore;

    async Task Because()
    {
        _cancellation.Cancel();
        _before = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("a")), _declaration));
        _invocationsBefore = _recorder.Invocations;
        _cancellation.Dispose();
        _cancellation = new();
        _recorder.Behaviour = (_, _) =>
        {
            _cancellation.Cancel();
            return new(new Cratis.Chronicle.ReadModels.ReadModelKey("late"));
        };
        _after = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("b")), _declaration));
        _cancellation.Dispose();
        _cancellation = new();
        _recorder.Behaviour = (_, _) =>
        {
            _cancellation.Cancel();
            throw new InvalidOperationException("secret detail");
        };
        _afterBeingUnrelatedFailure = await Catch.Exception(async () => await CommandKeyResolutions.ResolveAsync(ContextFor(new("c")), _declaration));
    }

    [Fact] void should_not_invoke_the_resolver_when_already_cancelled() => (_before is OperationCanceledException && _invocationsBefore == 0).ShouldBeTrue();
    [Fact] void should_not_return_a_key_resolved_after_cancellation() => _after.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_not_leak_a_resolver_failure_after_cancellation() => _afterBeingUnrelatedFailure.ShouldBeOfExactType<OperationCanceledException>();
}
