// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_returning_events_with_concurrency_scopes;

public class and_the_append_has_concurrency_violations : given.a_command_returning_scoped_events
{
    void Establish() => _append = _ => AppendManyResult.Failed(Correlation, [new AppendError("Concurrency violation")]) with
    {
        ConcurrencyViolations = [new(_source, EventSequenceNumber.First, new(1))]
    };

    async Task Because() => _result = await Execute(new OffCommand());

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_be_retryable() => _result.IsRetryable.ShouldBeFalse();
    [Fact] void should_not_carry_a_retry_delay() => _result.RetryAfter.ShouldBeNull();
    [Fact] void should_not_map_to_service_unavailable() => Http.EndpointRouteHelper.GetStatusCode(_result).ShouldNotEqual(System.Net.HttpStatusCode.ServiceUnavailable);
    [Fact] void should_not_send_a_retry_after_header() => Http.EndpointRouteHelper.GetRetryAfterHeader(_result).ShouldBeNull();
}
