// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Transactions;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;

public class a_subscription_that_fails_after_the_unit_began : an_observed_transactional_scope
{
    protected UnitOfWorkManager _manager;
    protected bool _unitBegan;
    protected Action _beforeFailing = () => { };

    void Establish()
    {
        var eventStore = Substitute.For<IEventStore>();
        _manager = new(eventStore);
        var outbox = Substitute.For<IEventSequence>();
        outbox.AppendOperations.Returns(_ =>
        {
            _unitBegan = _manager.TryGetFor(_correlationId, out var _);
            _beforeFailing();
            throw new InvalidOperationException("The subscription failed.");
        });
        eventStore.GetEventSequence(EventSequenceId.Outbox).Returns(outbox);
        _serviceProvider.GetService(typeof(IEventStore)).Returns(eventStore);
        _serviceProvider.GetService(typeof(IUnitOfWorkManager)).Returns(_manager);
    }
}
