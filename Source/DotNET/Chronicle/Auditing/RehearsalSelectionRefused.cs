// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// A caller's selection of a rehearsal was refused.
/// </summary>
/// <param name="Tenant">The tenant, or empty when there is none.</param>
/// <param name="Rehearsal">The rehearsal asked for, when it is a valid name; otherwise empty.</param>
/// <param name="Detail">The override permission of the caller.</param>
[EventType]
public record RehearsalSelectionRefused(string Tenant, string Rehearsal, string Detail);
