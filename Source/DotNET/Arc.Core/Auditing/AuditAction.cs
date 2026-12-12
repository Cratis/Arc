// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Auditing;

/// <summary>
/// Defines what was audited. The values are stable: they are the event ids of the audit log entries.
/// </summary>
public enum AuditAction
{
    /// <summary>
    /// Nothing was audited. Never recorded.
    /// </summary>
    None = 0,

    /// <summary>
    /// A caller's selection of a rehearsal was confirmed for AuthProxy (<c>purpose=select</c>).
    /// </summary>
    RehearsalSelectionConfirmed = 9100,

    /// <summary>
    /// A caller's selection of a rehearsal was refused (<c>purpose=select</c>).
    /// </summary>
    RehearsalSelectionRefused = 9101,

    /// <summary>
    /// An earlier selection of a rehearsal no longer holds (<c>purpose=revalidate</c>).
    /// </summary>
    RehearsalRevalidationRefused = 9102,

    /// <summary>
    /// A caller's selection of a tenant was confirmed.
    /// </summary>
    TenantSelectionConfirmed = 9103,

    /// <summary>
    /// A caller's selection of a tenant was refused.
    /// </summary>
    TenantSelectionRefused = 9104,

    /// <summary>
    /// An earlier selection of a tenant no longer holds.
    /// </summary>
    TenantRevalidationRefused = 9105,

    /// <summary>
    /// A host reached directly accepted a request to run in a rehearsal, without AuthProxy.
    /// </summary>
    NonDefaultContextAccepted = 9106,

    /// <summary>
    /// A request carried availability overrides the caller may apply.
    /// </summary>
    AvailabilityOverridesUsed = 9107
}
