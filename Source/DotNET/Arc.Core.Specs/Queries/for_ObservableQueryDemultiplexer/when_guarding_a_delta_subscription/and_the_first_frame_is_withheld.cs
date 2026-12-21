// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_guarding_a_delta_subscription;

public class and_the_first_frame_is_withheld : given.a_delta_subscription
{
    readonly List<ObservableQueryEmissionContext> _guardCalls = [];

    void Establish()
    {
        _emissionGuards.HasGuards.Returns(true);
        _emissionGuards.Guard(Arg.Any<ObservableQueryEmissionContext>()).Returns(call =>
        {
            _guardCalls.Add(call.Arg<ObservableQueryEmissionContext>());
            _signals.Signal();
            return Task.FromResult(_guardCalls.Count == 1
                ? ObservableQueryEmissionVerdict.Suppress
                : ObservableQueryEmissionVerdict.Allow);
        });
    }

    async Task Because()
    {
        Subscribe();
        _subject.OnNext([new Item(1, "a")]);
        await WaitFor(() => _guardCalls.Count == 1);

        await EmitAndWait([new Item(1, "a"), new Item(2, "b")]);
    }

    [Fact] void should_not_send_the_withheld_snapshot() => _results.Count.ShouldEqual(1);
    [Fact] void should_send_the_complete_snapshot_next() => IdsIn(_results[0]).ShouldEqual([1, 2]);
    [Fact] void should_not_send_a_change_set() => _results[0].ChangeSet.ShouldBeNull();
    [Fact] void should_tell_the_guard_the_withheld_frame_was_first() => _guardCalls[0].IsFirstEmission.ShouldBeTrue();
}
