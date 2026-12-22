// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Auditing;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_beginning;

public class with_a_failed_subscription_and_a_failing_causation_manager : given.a_subscription_that_fails_after_the_unit_began
{
    Exception? _completionError;
    bool _unitRemains;

    void Establish() => _serviceProvider.GetService(typeof(ICausationManager)).Returns(_ => throw new InvalidOperationException("The causation manager cannot be created."));

    async Task Because()
    {
        var error = Catch.Exception(() => _scope.Begin(_context));
        _result = CommandResult.FromException(_correlationId, error);
        _completionError = await Catch.Exception(() => _scope.Complete(_context, _result));
        _scope.End(_context);
        _unitRemains = _manager.TryGetFor(_correlationId, out _);
    }

    [Fact] void should_have_begun_the_unit_before_failing() => _unitBegan.ShouldBeTrue();
    [Fact] void should_not_leave_the_unit_in_the_manager() => _unitRemains.ShouldBeFalse();
    [Fact] void should_not_add_a_completion_failure() => _completionError.ShouldBeNull();
}
