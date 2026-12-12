// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;

namespace Cratis.Arc.Chronicle.Auditing;

/// <summary>
/// The exception that is thrown when an audited action has no event to append.
/// </summary>
/// <param name="action">The action.</param>
public class UnknownAuditAction(AuditAction action) : Exception($"The audited action '{action}' has no event to append.");
