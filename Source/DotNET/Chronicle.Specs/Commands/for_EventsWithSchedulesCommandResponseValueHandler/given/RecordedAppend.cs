// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.given;

/// <summary>
/// What an append with schedules was given, and the result to answer it with.
/// </summary>
public class RecordedAppend
{
    /// <summary>
    /// Gets the events of the last append.
    /// </summary>
    public IEnumerable<EventForEventSourceId> Events { get; set; } = [];

    /// <summary>
    /// Gets the schedules of the last append.
    /// </summary>
    public IEnumerable<ScheduledEvent> Schedules { get; set; } = [];

    /// <summary>
    /// Gets or sets how many times it was called.
    /// </summary>
    public int Calls { get; set; }

    /// <summary>
    /// Gets or sets what answers the call.
    /// </summary>
    public Func<AppendManyResult> Result { get; set; } = () => new();
}
