// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope;

public class when_the_only_append_is_refused_temporarily : given.an_observed_transactional_scope
{
    async Task Because()
    {
        _scope.Begin(_context);
        _appends.OnNext([new(null!, AppendResult.Failed(_correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
        {
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        })]);
        _result = CommandResult.Success(_correlationId);
        await _scope.Complete(_context, _result);
    }

    [Fact] void should_be_retryable_because_nothing_was_written() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
}
