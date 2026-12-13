// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Arc.Auditing;

/// <summary>
/// The names Arc uses for audit logs and the request span attributes.
/// </summary>
public static class AuditTelemetry
{
    /// <summary>
    /// The log category of audit entries.
    /// </summary>
    public const string Category = "audit";

    /// <summary>
    /// The name of the span event added for each audited action.
    /// </summary>
    public const string SpanEvent = "cratis.audit";

    /// <summary>
    /// The span attribute naming the tenant of a request.
    /// </summary>
    public const string Tenant = "cratis.tenant";

    /// <summary>
    /// The span attribute naming the rehearsal of a request. Absent for production.
    /// </summary>
    public const string Rehearsal = "cratis.rehearsal";

    /// <summary>
    /// The span attribute telling whether a request runs in anything else than production without overrides.
    /// </summary>
    public const string SelectionElevated = "cratis.selection.elevated";

    /// <summary>
    /// The span event attribute naming the audited action.
    /// </summary>
    public const string Action = "cratis.audit.action";

    /// <summary>
    /// The span event attribute naming why a selection was refused, such as <c>not-available</c> or <c>forbidden</c>.
    /// </summary>
    public const string Refusal = "cratis.audit.refusal";

    /// <summary>
    /// Tags a request span with its tenant, its rehearsal and whether its selection is elevated.
    /// </summary>
    /// <param name="activity">The span of the request, if any.</param>
    /// <param name="tenant">The tenant, if any.</param>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <param name="elevated">Whether the request runs in a rehearsal or with availability overrides.</param>
    public static void Tag(Activity? activity, string? tenant, string? rehearsal, bool elevated)
    {
        if (activity is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(tenant))
        {
            activity.SetTag(Tenant, tenant);
        }

        activity.SetTag(Rehearsal, rehearsal).SetTag(SelectionElevated, elevated);
    }
}
