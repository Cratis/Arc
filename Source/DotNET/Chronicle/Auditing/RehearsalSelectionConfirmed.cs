// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// A caller's selection of a rehearsal was confirmed for AuthProxy.
/// </summary>
/// <param name="Tenant">The tenant, or empty when there is none.</param>
/// <param name="Rehearsal">The rehearsal selected.</param>
/// <param name="Detail">The override permission confirmed with it.</param>
[EventType]
public record RehearsalSelectionConfirmed(string Tenant, string Rehearsal, string Detail);
