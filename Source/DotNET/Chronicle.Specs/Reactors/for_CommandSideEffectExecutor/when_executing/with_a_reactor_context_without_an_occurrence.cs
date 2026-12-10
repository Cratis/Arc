// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Reactors.for_CommandSideEffectExecutor.when_executing;

public class with_a_reactor_context_without_an_occurrence : given.commands_that_read_the_receipt_time
{
    async Task Because()
    {
        var context = Context(new EventTimeReactor(), default);
        _result = await new CommandResultHandler(_executor).Handle(context, _store, _command);
    }

    [Fact] void should_execute_the_command() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_fall_back_to_the_clocks_now_and_today() =>
        (_observations.Readings.Single().Instant, _observations.Readings.Single().Today).ShouldEqual((_now, new DateOnly(2026, 2, 5)));
}
