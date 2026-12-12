// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals.for_ChronicleRehearsals.when_ensuring_registration;

public class and_the_event_store_is_a_declared_rehearsal : given.all_dependencies
{
    IEventStore _rehearsal;

    void Establish() => _rehearsal = EventStoreIn("acme~staging");

    async Task Because()
    {
        await _rehearsals.EnsureRegistered(_rehearsal);
        await _rehearsals.EnsureRegistered(_rehearsal);
    }

    [Fact] void should_register_in_the_production_namespace() => _client.Received(1).GetEventStore(new EventStoreName(EventStoreName), new EventStoreNamespaceName("acme"));
    [Fact] void should_register_it_once_with_its_merge_setting() => _branches.Received(1).RegisterRehearsal(new RehearsalName("Staging"), true, Arg.Any<CancellationToken>());
}
