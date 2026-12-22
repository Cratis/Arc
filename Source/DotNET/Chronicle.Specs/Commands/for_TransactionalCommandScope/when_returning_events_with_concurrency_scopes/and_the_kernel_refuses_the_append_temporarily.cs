// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_returning_events_with_concurrency_scopes;

public class and_the_kernel_refuses_the_append_temporarily : given.a_command_returning_scoped_events
{
    void Establish() => _append = _ =>
    {
        var error = new AppendError("ConstraintIndexUnavailable");
        _appends.OnNext([new(null!, AppendResult.Failed(Correlation, [error]) with
        {
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        })]);
        return AppendManyResult.Failed(Correlation, [error]) with { IsRetryable = true, RetryAfter = TimeSpan.FromSeconds(2) };
    };

    async Task Because() => _result = await Execute(new OffCommand());

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
    [Fact] void should_map_to_service_unavailable() => Http.EndpointRouteHelper.GetStatusCode(_result).ShouldEqual(System.Net.HttpStatusCode.ServiceUnavailable);
    [Fact] void should_send_the_retry_after_header() => Http.EndpointRouteHelper.GetRetryAfterHeader(_result).ShouldEqual("2");
}
