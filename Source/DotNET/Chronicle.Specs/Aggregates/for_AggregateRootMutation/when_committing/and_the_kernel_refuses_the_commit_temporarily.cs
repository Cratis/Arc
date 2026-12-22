// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Chronicle.Commands;
using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Transactions;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Aggregates.for_AggregateRootMutation.when_committing;

public class and_the_kernel_refuses_the_commit_temporarily : given.an_aggregate_mutation
{
    Subject<IEnumerable<AppendedEventWithResult>> _appends;
    TransactionalCommandScope _scope;
    CommandContext _context;
    CommandResult _result;
    AggregateRootCommitResult _commitResult;

    void Establish()
    {
        var correlationId = CorrelationId.New();
        _appends = new();
        var eventLog = Substitute.For<IEventLog>();
        eventLog.AppendOperations.Returns(_appends);
        var unitOfWorkManager = Substitute.For<IUnitOfWorkManager>();
        unitOfWorkManager.Begin(Arg.Any<CorrelationId>()).Returns(_unitOfWork);
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IUnitOfWorkManager)).Returns(unitOfWorkManager);
        serviceProvider.GetService(typeof(IEventLog)).Returns(eventLog);
        _scope = new();
        _context = new(correlationId, typeof(object), new object(), [], new(), ServiceProvider: serviceProvider);

        _unitOfWork.GetAppendErrors().Returns([new AppendError("ConstraintIndexUnavailable")]);
        _unitOfWork.IsRetryable.Returns(true);
        _unitOfWork.RetryAfter.Returns(TimeSpan.FromSeconds(2));
        _unitOfWork.Commit().Returns(_ =>
        {
            _appends.OnNext([new(null!, AppendResult.Failed(correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
            {
                IsRetryable = true,
                RetryAfter = TimeSpan.FromSeconds(2)
            })]);
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        _scope.Begin(_context);
        _commitResult = await _mutation.Commit();
        _result = _commitResult.ToCommandResult(_context.CorrelationId);
    }

    void Destroy() => _appends.Dispose();

    [Fact] void should_fail_the_commit() => _commitResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_commit_as_retryable() => _commitResult.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_kernels_retry_delay() => _commitResult.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
    [Fact] void should_map_to_service_unavailable() => Http.EndpointRouteHelper.GetStatusCode(_result).ShouldEqual(System.Net.HttpStatusCode.ServiceUnavailable);
    [Fact] void should_carry_the_retry_delay_to_the_response() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
}
