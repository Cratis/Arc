// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_merging_retry_delays : Specification
{
    CommandResult _result;
    CommandResult _shortRefusal;
    CommandResult _longRefusal;
    CommandResult _error;

    void Establish()
    {
        var id = CorrelationId.New();
        _result = CommandResult.Success(id);
        _shortRefusal = CommandResult.Retryable(id, "Please retry", TimeSpan.FromSeconds(1));
        _longRefusal = CommandResult.Retryable(id, "Please retry", TimeSpan.FromSeconds(3));
        _error = CommandResult.Error(id, "An error occurred");
        _error.RetryAfter = TimeSpan.FromSeconds(5);
    }

    void Because() => _result.MergeWith(_shortRefusal, _longRefusal, _error);

    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_longest_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(3));
}
