// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_completing;

public class and_the_commit_is_refused_temporarily : given.an_observed_transactional_scope
{
    void Establish()
    {
        _unitOfWork = Substitute.For<UnitOfWorkWithNamedTags>();
        _unitOfWorkManager.Begin(Arg.Any<CorrelationId>()).Returns(_unitOfWork);
        _unitOfWork.GetEvents().Returns([new object()]);
        _unitOfWork.GetAppendErrors().Returns([new AppendError("ConstraintIndexUnavailable")]);
        _unitOfWork.IsRetryable.Returns(true);
        _unitOfWork.RetryAfter.Returns(TimeSpan.FromSeconds(2));
        _unitOfWork.Commit().Returns(_ =>
        {
            _appends.OnNext([new(null!, AppendResult.Failed(_correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
            {
                IsRetryable = true,
                RetryAfter = TimeSpan.FromSeconds(2)
            })]);
            return Task.CompletedTask;
        });
        _result = CommandResult.Success(_correlationId);
    }

    async Task Because()
    {
        _scope.Begin(_context);
        await _scope.Complete(_context, _result);
    }

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
    [Fact] void should_map_to_service_unavailable() => Http.EndpointRouteHelper.GetStatusCode(_result).ShouldEqual(System.Net.HttpStatusCode.ServiceUnavailable);
}
