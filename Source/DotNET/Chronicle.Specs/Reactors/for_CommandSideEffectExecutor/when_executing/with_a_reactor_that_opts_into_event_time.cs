// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Reactors.for_CommandSideEffectExecutor.when_executing;

public class with_a_reactor_that_opts_into_event_time : given.commands_that_read_the_receipt_time
{
    async Task Because()
    {
        var context = Context(new EventTimeReactor(), _occurred);
        _result = await new CommandsResultHandler(_executor).Handle(context, _store, new[] { _command, new ReadTime() });
        _after = new OperationContextAccessor().ReceivedAt;
    }

    [Fact] void should_execute_both_commands() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_use_the_events_now_and_today_for_both_commands() =>
        _observations.Readings.Select(reading => (reading.Instant, reading.Today)).ShouldEqual(new[]
        {
            (_occurred, new DateOnly(2026, 2, 1)), (_occurred, new DateOnly(2026, 2, 1))
        });
    [Fact] void should_keep_a_distinct_operation_per_command() => _observations.Operations.OfType<object>().Distinct().Count().ShouldEqual(2);
    [Fact] void should_restore_the_calling_flow_after_the_batch() => _after.ShouldBeNull();
}
