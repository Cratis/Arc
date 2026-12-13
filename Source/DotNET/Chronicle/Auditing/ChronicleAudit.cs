// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// Represents the <see cref="IAudit"/> of the Arc Chronicle package: it records like the default and also appends an event for every
/// audited action to the event log, with the caller as the event source.
/// </summary>
/// <remarks>
/// The trail belongs to production: an action audited while a request runs in a rehearsal is appended to production's
/// event log, not the rehearsal's, so it survives the rehearsal being reset or merged.
/// </remarks>
/// <param name="inner">The <see cref="IAudit"/> that logs and adds the span event.</param>
/// <param name="eventStore">Gives the <see cref="IEventStore"/> whose event log the events are appended to.</param>
[IgnoreConvention]
public class ChronicleAudit(IAudit inner, Func<Task<IEventStore>> eventStore) : IAudit
{
    /// <summary>
    /// The event source of actions whose caller is not known.
    /// </summary>
    public const string AnonymousEventSource = "anonymous";

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleAudit"/> class.
    /// </summary>
    /// <param name="inner">The <see cref="IAudit"/> that logs and adds the span event.</param>
    /// <param name="eventStore">The <see cref="IEventStore"/> whose event log the events are appended to.</param>
    public ChronicleAudit(IAudit inner, IEventStore eventStore)
        : this(inner, () => Task.FromResult(eventStore))
    {
    }

    /// <summary>
    /// Gets the event an audited action is appended as.
    /// </summary>
    /// <param name="record">The <see cref="AuditRecord"/>.</param>
    /// <returns>The event.</returns>
    /// <exception cref="UnknownAuditAction">The action has no event.</exception>
    public static object ToEvent(AuditRecord record)
    {
        var tenant = record.Tenant ?? string.Empty;
        var rehearsal = record.Rehearsal ?? string.Empty;
        var detail = record.Detail ?? string.Empty;
        var refusal = record.Refusal ?? string.Empty;
        return record.Action switch
        {
            AuditAction.RehearsalSelectionConfirmed => new RehearsalSelectionConfirmed(tenant, rehearsal, detail),
            AuditAction.RehearsalSelectionRefused => new RehearsalSelectionRefused(tenant, rehearsal, detail, refusal),
            AuditAction.RehearsalRevalidationRefused => new RehearsalRevalidationRefused(tenant, rehearsal, detail, refusal),
            AuditAction.TenantSelectionConfirmed => new TenantSelectionConfirmed(tenant, rehearsal, detail),
            AuditAction.TenantSelectionRefused => new TenantSelectionRefused(tenant, rehearsal, detail),
            AuditAction.TenantRevalidationRefused => new TenantRevalidationRefused(tenant, rehearsal, detail),
            AuditAction.NonDefaultContextAccepted => new NonDefaultContextAccepted(tenant, rehearsal, detail),
            AuditAction.AvailabilityOverridesUsed => new AvailabilityOverridesUsed(tenant, rehearsal, detail),
            _ => throw new UnknownAuditAction(record.Action)
        };
    }

    /// <inheritdoc/>
    public async ValueTask Record(AuditRecord record)
    {
        await inner.Record(record);
        var store = await eventStore();
        await store.EventLog.Append(new EventSourceId(record.Subject ?? AnonymousEventSource), ToEvent(record));
    }
}
