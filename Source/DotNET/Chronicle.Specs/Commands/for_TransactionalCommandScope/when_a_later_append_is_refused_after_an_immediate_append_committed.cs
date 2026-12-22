// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope;

public class when_a_later_append_is_refused_after_an_immediate_append_committed : given.an_observed_transactional_scope
{
    async Task Because()
    {
        _scope.Begin(_context);
        _appends.OnNext([new(null!, AppendResult.Success(_correlationId, new EventSequenceNumber(42)))]);
        _appends.OnNext([new(null!, AppendResult.Failed(_correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
        {
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        })]);
        _result = CommandResult.Success(_correlationId);
        await _scope.Complete(_context, _result);
    }

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_be_retryable_because_a_retry_would_duplicate_the_committed_write() => _result.IsRetryable.ShouldBeFalse();
    [Fact] void should_not_report_a_retry_delay() => _result.RetryAfter.ShouldBeNull();
}
