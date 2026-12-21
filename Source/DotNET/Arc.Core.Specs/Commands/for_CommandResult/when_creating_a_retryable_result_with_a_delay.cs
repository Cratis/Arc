// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_creating_a_retryable_result_with_a_delay : Specification
{
    const string Message = "Please retry the request";
    static readonly TimeSpan _delay = TimeSpan.FromSeconds(1);
    CommandResult _result;

    void Because() => _result = CommandResult.Retryable(CorrelationId.New(), Message, _delay);

    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_delay() => _result.RetryAfter.ShouldEqual(_delay);
    [Fact] void should_keep_the_message() => _result.ExceptionMessages.ShouldContainOnly(Message);
    [Fact] void should_stay_authorized() => _result.IsAuthorized.ShouldBeTrue();
}
