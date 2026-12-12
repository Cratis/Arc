// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// An earlier selection of a tenant no longer holds.
/// </summary>
/// <param name="Tenant">The tenant that was selected.</param>
/// <param name="Rehearsal">The rehearsal, or empty for production.</param>
/// <param name="Detail">What else describes the selection.</param>
[EventType]
public record TenantRevalidationRefused(string Tenant, string Rehearsal, string Detail);
