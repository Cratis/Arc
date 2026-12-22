// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Commands;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope;

public class when_a_default_log_append_is_refused_after_an_outbox_append_committed : given.an_observed_transactional_scope
{
    Subject<IEnumerable<AppendedEventWithResult>> _outboxAppends;

    void Establish()
    {
        _outboxAppends = new();
        var outbox = Substitute.For<IEventSequence>();
        outbox.AppendOperations.Returns(_outboxAppends);
        var eventStore = Substitute.For<IEventStore>();
        eventStore.GetEventSequence(EventSequenceId.Outbox).Returns(outbox);
        _serviceProvider.GetService(typeof(IEventStore)).Returns(eventStore);
    }

    async Task Because()
    {
        _scope.Begin(_context);
        _outboxAppends.OnNext([new(null!, AppendResult.Success(_correlationId, new EventSequenceNumber(7)))]);
        _appends.OnNext([new(null!, AppendResult.Failed(_correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
        {
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        })]);
        _result = CommandResult.Success(_correlationId);
        await _scope.Complete(_context, _result);
    }

    void Destroy() => _outboxAppends.Dispose();

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_be_retryable_because_a_retry_would_duplicate_the_outbox_write() => _result.IsRetryable.ShouldBeFalse();
}
