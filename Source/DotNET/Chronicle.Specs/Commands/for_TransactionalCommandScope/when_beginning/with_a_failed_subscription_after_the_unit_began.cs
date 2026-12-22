// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_beginning;

public class with_a_failed_subscription_after_the_unit_began : given.a_subscription_that_fails_after_the_unit_began
{
    Exception _error;
    bool _unitRemains;
    bool _ambientRemains;

    async Task Because()
    {
        _error = Catch.Exception(() => _scope.Begin(_context));
        _result = CommandResult.FromException(_correlationId, _error);
        await _scope.Complete(_context, _result);
        _scope.End(_context);
        _unitRemains = _manager.TryGetFor(_correlationId, out _);
        _ambientRemains = CommandTransaction.TryGetActive(out _);
    }

    [Fact] void should_have_begun_the_unit_before_failing() => _unitBegan.ShouldBeTrue();
    [Fact] void should_not_leave_the_unit_in_the_manager() => _unitRemains.ShouldBeFalse();
    [Fact] void should_clear_the_ambient_transaction() => _ambientRemains.ShouldBeFalse();
    [Fact] void should_only_report_the_original_failure() => _result.ExceptionMessages.ShouldContainOnly("The subscription failed.");
    [Fact] void should_report_known_noncommit() => _scope.GetCommitDisposition(_context).ShouldEqual(CommandCommitDisposition.NotCommitted);
}
