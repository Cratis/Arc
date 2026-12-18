// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSources;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.given;

public class a_definition_routed_events_with_schedules_handler : an_events_with_schedules_handler
{
    protected const string EventStreamName = "Trial";
    protected readonly NamedTag[] _namedTags = [new("plan", "trial")];

    void Establish()
    {
        _commandContext.Values[WellKnownCommandContextKeys.EventSource] = typeof(TrialAccount);
        _commandContext.Values[WellKnownCommandContextKeys.EventStream] = EventStreamName;
        _commandContext.Values[WellKnownCommandContextKeys.EventTags] = _namedTags;
    }

    [EventSource]
    [EventStream(EventStreamName)]
    public class TrialAccount : IEventSource;
}
