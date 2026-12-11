// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// A caller's selection of a tenant was refused.
/// </summary>
/// <param name="Tenant">The tenant asked for.</param>
/// <param name="Rehearsal">The rehearsal, or empty for production.</param>
/// <param name="Detail">What else describes the selection.</param>
[EventType]
public record TenantSelectionRefused(string Tenant, string Rehearsal, string Detail);
