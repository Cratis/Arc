// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Auditing;

/// <summary>
/// Defines where audited actions, such as switching tenants and rehearsals and using availability overrides, are recorded.
/// </summary>
/// <remarks>
/// The default writes structured logs in the <see cref="AuditTelemetry.Category"/> category with stable event ids and adds an
/// OpenTelemetry span event. The Arc Chronicle package also appends an event for every audited action. Recording never fails the
/// request it audits.
/// </remarks>
public interface IAudit
{
    /// <summary>
    /// Records an audited action.
    /// </summary>
    /// <param name="record">The <see cref="AuditRecord"/>.</param>
    /// <returns>A task for continuation.</returns>
    ValueTask Record(AuditRecord record);
}
