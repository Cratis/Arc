// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// A host reached directly accepted a request to run in a rehearsal, without AuthProxy.
/// </summary>
/// <param name="Tenant">The tenant, or empty when there is none.</param>
/// <param name="Rehearsal">The rehearsal the request runs in.</param>
/// <param name="Detail">Why it was accepted: <c>Development</c> or <c>Policy</c>.</param>
[EventType]
public record NonDefaultContextAccepted(string Tenant, string Rehearsal, string Detail);
