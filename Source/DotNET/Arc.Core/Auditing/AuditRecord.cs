// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Auditing;

/// <summary>
/// Represents one audited action.
/// </summary>
/// <param name="Action">What was audited.</param>
/// <param name="Subject">The caller the action was for, if known. Never a credential.</param>
/// <param name="Tenant">The tenant the action happened in, if any.</param>
/// <param name="Rehearsal">The rehearsal the action was about, or <see langword="null"/> for production.</param>
/// <param name="Detail">What else describes the action, such as the trust that accepted a context or the override permission.</param>
public record AuditRecord(AuditAction Action, string? Subject, string? Tenant, string? Rehearsal, string? Detail = null);
