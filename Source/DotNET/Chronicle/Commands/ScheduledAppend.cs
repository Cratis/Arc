// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// An event a command wants Chronicle to append later, returned from a command handler beside the events to append now.
/// </summary>
/// <remarks>
/// A command that records a fact and the moment it ends makes two changes that belong together: the event, and the schedule of
/// the event that ends it. Return both and Arc commits them in one transaction, so a refused event never leaves a schedule behind
/// and a crash never leaves a fact that never ends:
/// <code language="csharp">
/// public IEnumerable&lt;object&gt; Handle() =&gt;
/// [
///     new TrialGranted(Days),
///     // Same key, so granting again replaces the pending end.
///     new ScheduledAppend($"trial:{Id}", DateTimeOffset.UtcNow.AddDays(Days), new TrialExpired())
/// ];
/// </code>
/// The key names the schedule and is unique in the event sequence. The event is frozen when the command runs, so it carries what it
/// needs; event types with personal or protected data cannot be scheduled. The scheduled event is appended to the command's event
/// source unless <see cref="EventSourceId"/> names another.
/// </remarks>
/// <param name="Key">The key of the schedule. A pending schedule of the same key is replaced.</param>
/// <param name="Due">When the event is appended.</param>
/// <param name="Event">The event to append.</param>
/// <param name="EventSourceId">Optionally the event source to append to; defaults to the command's.</param>
public record ScheduledAppend(string Key, DateTimeOffset Due, object Event, EventSourceId? EventSourceId = default);
