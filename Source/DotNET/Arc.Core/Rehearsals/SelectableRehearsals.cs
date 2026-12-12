// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents what the caller may select, as AuthProxy confirms it.
/// </summary>
/// <param name="Rehearsals">The names of the rehearsals the caller may select.</param>
/// <param name="OverridePermission">How far the caller may override availability: <c>none</c>, <c>narrow</c> or <c>widen</c>.</param>
public record SelectableRehearsals(IReadOnlyList<string> Rehearsals, string OverridePermission);
