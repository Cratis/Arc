// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// An earlier selection of a rehearsal no longer holds.
/// </summary>
/// <param name="Tenant">The tenant, or empty when there is none.</param>
/// <param name="Rehearsal">The rehearsal that was selected.</param>
/// <param name="Detail">The override permission of the caller.</param>
[EventType]
public record RehearsalRevalidationRefused(string Tenant, string Rehearsal, string Detail);
