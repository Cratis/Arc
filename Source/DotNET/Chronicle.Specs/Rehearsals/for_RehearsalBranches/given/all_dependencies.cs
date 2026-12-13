// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalBranches.given;

public class all_dependencies : Specification
{
    protected IChronicleClient _client;
    protected IEventStore _production;
    protected IBranches _productionBranches;
    protected IRehearsals _rehearsals;
    protected BranchLease _lease;

    void Establish()
    {
        _productionBranches = Substitute.For<IBranches>();
        _production = EventStoreIn("acme");
        _client = Substitute.For<IChronicleClient>();
        _client.GetEventStore(Arg.Any<EventStoreName>(), new EventStoreNamespaceName("acme")).Returns(_production);
        _rehearsals = new DeclaredRehearsals([new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default)]);
        _lease = new(TimeSpan.FromHours(4), TimeSpan.FromDays(1));
    }

    protected RehearsalBranches BranchesFor(IEventStore eventStore) =>
        new(eventStore, _client, _rehearsals, store => store == _production ? _productionBranches : Substitute.For<IBranches>());

    protected static IEventStore EventStoreIn(EventStoreNamespaceName @namespace)
    {
        var eventStore = Substitute.For<IEventStore>();
        eventStore.Name.Returns(new EventStoreName("store"));
        eventStore.Namespace.Returns(@namespace);
        return eventStore;
    }
}
