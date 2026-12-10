// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Reactors.for_CommandSideEffectExecutor.when_executing;

public class with_an_opted_in_reactor_returning_events_and_commands : given.commands_that_read_the_receipt_time
{
    async Task Because()
    {
        var context = Context(new EventTimeReactor(), _occurred);
        _result = await new EventsAndCommandsResultHandler(_executor).Handle(context, _store, new object[] { new TimeRecorded(), _command });
    }

    [Fact] void should_execute_the_command() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_use_the_events_receipt_for_the_command() => _observations.Readings.Single().Instant.ShouldEqual(_occurred);
}
