// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_beginning;

public class with_a_later_subscription_that_fails : given.an_observed_transactional_scope
{
    Exception _error;

    void Establish()
    {
        var outbox = Substitute.For<IEventSequence>();
        outbox.AppendOperations.Returns(new FailingSubscription());
        var eventStore = Substitute.For<IEventStore>();
        eventStore.GetEventSequence(EventSequenceId.Outbox).Returns(outbox);
        _serviceProvider.GetService(typeof(IEventStore)).Returns(eventStore);
    }

    void Because() => _error = Catch.Exception(() => _scope.Begin(_context));

    [Fact] void should_fail_the_begin() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_release_the_subscription_acquired_before_the_failure() => _appends.HasObservers.ShouldBeFalse();

    sealed class FailingSubscription : IObservable<IEnumerable<AppendedEventWithResult>>
    {
        public IDisposable Subscribe(IObserver<IEnumerable<AppendedEventWithResult>> observer) => throw new InvalidOperationException("The subscription failed.");
    }
}
