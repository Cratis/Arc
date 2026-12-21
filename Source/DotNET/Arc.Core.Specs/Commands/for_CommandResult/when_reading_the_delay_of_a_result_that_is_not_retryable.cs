// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_reading_the_delay_of_a_result_that_is_not_retryable : Specification
{
    CommandResult _result;
    TimeSpan? _delay;

    void Establish() => _result = new CommandResult { RetryAfter = TimeSpan.FromSeconds(1) };
    void Because() => _delay = _result.RetryAfter;

    [Fact] void should_not_carry_a_retry_delay() => _delay.ShouldBeNull();
}
