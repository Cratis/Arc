// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_beginning;

public class with_an_event_store_registration_that_fails : given.an_observed_transactional_scope
{
    Exception _error;

    void Establish() => _serviceProvider.GetService(typeof(IEventStore)).Returns(_ => throw new InvalidOperationException("The event store cannot be created."));

    void Because() => _error = Catch.Exception(() => _scope.Begin(_context));

    [Fact] void should_fail_instead_of_hiding_the_broken_registration() => _error.ShouldBeOfExactType<InvalidOperationException>();
}
