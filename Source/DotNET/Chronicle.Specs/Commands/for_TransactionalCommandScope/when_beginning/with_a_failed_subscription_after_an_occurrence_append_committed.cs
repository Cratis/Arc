// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Occurrences;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Occurrences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_beginning;

public class with_a_failed_subscription_after_an_occurrence_append_committed : given.a_subscription_that_fails_after_the_unit_began
{
    OccurrenceExecution _execution;
    bool _unitRemains;

    void Establish()
    {
        _execution = new(new EffectKey("occurrence-1", "effect", new LeaseToken("occurrence-1", 1)), "SomeCommand");
        _beforeFailing = () => _appends.OnNext([new(null!, AppendResult.Success(_correlationId, new EventSequenceNumber(42)))]);
    }

    async Task Because()
    {
        using var execution = OccurrenceExecution.Begin(_execution);
        var error = Catch.Exception(() => _scope.Begin(_context));
        _result = CommandResult.FromException(_correlationId, error);
        await _scope.Complete(_context, _result);
        _scope.End(_context);
        _unitRemains = _manager.TryGetFor(_correlationId, out _);
    }

    [Fact] void should_have_begun_the_unit_before_failing() => _unitBegan.ShouldBeTrue();
    [Fact] void should_record_the_append_so_no_receipt_is_written() => _execution.AppendedImmediately.ShouldBeTrue();
    [Fact] void should_not_leave_the_unit_in_the_manager() => _unitRemains.ShouldBeFalse();
}
