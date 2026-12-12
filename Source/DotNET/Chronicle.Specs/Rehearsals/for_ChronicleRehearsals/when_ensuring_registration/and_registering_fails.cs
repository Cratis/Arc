// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals.for_ChronicleRehearsals.when_ensuring_registration;

public class and_registering_fails : given.all_dependencies
{
    IEventStore _rehearsal;
    Exception? _error;

    void Establish()
    {
        _rehearsal = EventStoreIn("acme~staging");
        _branches.RegisterRehearsal(Arg.Any<RehearsalName>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Chronicle is not reachable")), Task.CompletedTask);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _rehearsals.EnsureRegistered(_rehearsal));
        await _rehearsals.EnsureRegistered(_rehearsal);
    }

    [Fact] void should_not_fail_the_work() => _error.ShouldBeNull();
    [Fact] void should_try_again_on_the_next_use() => _branches.Received(2).RegisterRehearsal(new RehearsalName("Staging"), true, Arg.Any<CancellationToken>());
}
