// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals.for_ChronicleRehearsals.when_ensuring_registration;

public class and_the_event_store_is_production : given.all_dependencies
{
    async Task Because() => await _rehearsals.EnsureRegistered(EventStoreIn("acme"));

    [Fact] void should_register_nothing() => _branches.DidNotReceive().RegisterRehearsal(Arg.Any<RehearsalName>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
}
