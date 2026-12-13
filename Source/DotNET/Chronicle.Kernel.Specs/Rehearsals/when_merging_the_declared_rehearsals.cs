// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Chronicle merges a rehearsal only when it was registered to allow it, so merging proves the setting each rehearsal was
/// registered with.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleKernelFixture"/>.</param>
[Collection(ChronicleKernelCollection.Name)]
public class when_merging_the_declared_rehearsals(ChronicleKernelFixture fixture) : given.an_application_with_rehearsals(fixture)
{
    IImmutableList<AppendedEvent> _production;
    Exception? _stagingMerge;
    Exception? _demoMerge;

    async Task Because()
    {
        (await RunInRehearsal(Staging, new RecordGreeting(_eventSourceId, "Hello"))).IsSuccess.ShouldBeTrue();
        var production = await Production();
        _stagingMerge = await Catch.Exception(async () => await production.Branches.MergeRehearsal(new RehearsalName(Staging)));
        _demoMerge = await Catch.Exception(async () => await production.Branches.MergeRehearsal(new RehearsalName(Demo)));
        _production = await EventsIn(production);
    }

    [Fact] void should_merge_the_rehearsal_that_allows_it() => _stagingMerge.ShouldBeNull();
    [Fact] void should_bring_its_events_into_production() => _production.Count.ShouldEqual(1);
    [Fact] void should_refuse_to_merge_the_rehearsal_that_does_not_allow_it() => (_demoMerge?.Message ?? string.Empty).ShouldContain("does not allow merging");
}
