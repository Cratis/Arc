// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Rehearsals;

[Collection(ChronicleKernelCollection.Name)]
public class when_a_command_runs_in_a_rehearsal(ChronicleKernelFixture fixture) : given.an_application_with_rehearsals(fixture)
{
    CommandResult _result;
    IImmutableList<AppendedEvent> _rehearsal;
    IImmutableList<AppendedEvent> _production;

    async Task Because()
    {
        _result = await RunInRehearsal(Staging, new RecordGreeting(_eventSourceId, "Hello"));
        _rehearsal = await EventsIn(await Rehearsal(Staging));
        _production = await EventsIn(await Production());
    }

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_event_to_the_rehearsal() => _rehearsal.Count.ShouldEqual(1);
    [Fact] void should_carry_the_rehearsal_on_the_event_context() => (_rehearsal[0].Context.Rehearsal?.Value ?? string.Empty).ToLowerInvariant().ShouldEqual(Staging.ToLowerInvariant());
    [Fact] void should_not_append_to_production() => _production.ShouldBeEmpty();
}
