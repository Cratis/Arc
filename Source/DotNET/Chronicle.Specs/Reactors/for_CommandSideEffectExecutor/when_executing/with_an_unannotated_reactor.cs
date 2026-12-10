// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Reactors.SideEffects;

namespace Cratis.Arc.Chronicle.Reactors.for_CommandSideEffectExecutor.when_executing;

public class with_an_unannotated_reactor : given.commands_that_read_the_receipt_time
{
    async Task Because()
    {
        var context = Context(new WallClockReactor(), _occurred);
        _result = await new CommandInvocationResultHandler(_executor).Handle(context, _store, Invoke.Command(_command));
    }

    [Fact] void should_execute_the_command() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_use_the_clocks_now_and_today_instead_of_the_events() =>
        (_observations.Readings.Single().Instant, _observations.Readings.Single().Today).ShouldEqual((_now, new DateOnly(2026, 2, 5)));
}
