// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Chronicle.Rehearsals.for_ChronicleRehearsals.given;

public class all_dependencies : Specification
{
    protected const string EventStoreName = "store";
    protected IChronicleClient _client;
    protected IEventStore _production;
    protected IBranches _branches;
    protected ChronicleRehearsals _rehearsals;

    void Establish()
    {
        _branches = Substitute.For<IBranches>();
        _production = Substitute.For<IEventStore>();
        _client = Substitute.For<IChronicleClient>();
        _client.GetEventStore(Arg.Any<global::Cratis.Chronicle.EventStoreName>(), Arg.Any<EventStoreNamespaceName?>()).Returns(_production);

        var declared = new DeclaredRehearsals([new("Staging", "Against the partners' test systems", [], [], new RehearsalChronicleSettings(AllowMerge: true))]);
        _rehearsals = new ChronicleRehearsals(declared, _client, NullLogger<ChronicleRehearsals>.Instance, eventStore => eventStore == _production ? _branches : Substitute.For<IBranches>());
    }

    protected static IEventStore EventStoreIn(EventStoreNamespaceName @namespace)
    {
        var eventStore = Substitute.For<IEventStore>();
        eventStore.Name.Returns(new global::Cratis.Chronicle.EventStoreName(EventStoreName));
        eventStore.Namespace.Returns(@namespace);
        return eventStore;
    }
}
