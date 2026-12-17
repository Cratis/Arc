// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class and_the_append_is_refused : given.an_events_with_schedules_handler
{
    CommandResult _result;

    void Establish() => _appendResult = new AppendManyResult { CorrelationId = _correlationId, Errors = [AppendError.SchedulesRefused] };

    async Task Because() => _result = await _handler.Handle(_commandContext, new object[] { new TrialGranted(14), new ScheduledAppend("trial", _due, new TrialExpired("later")) });

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
}
