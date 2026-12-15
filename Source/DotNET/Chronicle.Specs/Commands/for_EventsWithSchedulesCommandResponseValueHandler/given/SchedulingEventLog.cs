// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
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

/// <summary>
/// An <see cref="IEventLog"/> that answers <see cref="IEventSequence.AppendManyWithSchedules"/> itself and leaves the rest to a substitute.
/// A substitute cannot intercept it, because it is a default interface method.
/// </summary>
public class SchedulingEventLog : DispatchProxy
{
    IEventLog _inner = null!;
    RecordedAppend _recorded = null!;

    /// <summary>
    /// Creates the event log.
    /// </summary>
    /// <param name="inner">The substitute that answers everything else.</param>
    /// <param name="recorded">Where the append with schedules is recorded.</param>
    /// <returns>The event log.</returns>
    public static IEventLog Create(IEventLog inner, RecordedAppend recorded)
    {
        var proxy = Create<IEventLog, SchedulingEventLog>();
        var scheduling = (SchedulingEventLog)(object)proxy;
        scheduling._inner = inner;
        scheduling._recorded = recorded;
        return proxy;
    }

    /// <inheritdoc/>
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == nameof(IEventSequence.AppendManyWithSchedules))
        {
            _recorded.Calls++;
            _recorded.Events = (IEnumerable<EventForEventSourceId>)args![0]!;
            _recorded.Schedules = (IEnumerable<ScheduledEvent>)args[1]!;
            return Task.FromResult(_recorded.Result());
        }

        try
        {
            return targetMethod.Invoke(_inner, args);
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            throw error.InnerException;
        }
    }
}
