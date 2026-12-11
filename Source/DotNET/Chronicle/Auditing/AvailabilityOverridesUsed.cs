// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// A request carried availability overrides the caller may apply.
/// </summary>
/// <param name="Tenant">The tenant, or empty when there is none.</param>
/// <param name="Rehearsal">The rehearsal the request runs in, or empty for production.</param>
/// <param name="Detail">The override permission: <c>narrow</c> or <c>widen</c>.</param>
[EventType]
public record AvailabilityOverridesUsed(string Tenant, string Rehearsal, string Detail);
