// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents what a caller may select, as answered by the selection confirmation endpoint.
/// </summary>
/// <param name="Rehearsals">The names of the rehearsals the caller may select.</param>
/// <param name="OverridePermission">How far the caller may override availability inside the asked rehearsal: <c>none</c>, <c>narrow</c> or <c>widen</c>. Production has none.</param>
/// <param name="Refusal">Why the caller may not select the asked rehearsal: <c>not-available</c>, <c>forbidden</c>, <c>switching-not-allowed</c> or <c>undeclared</c>; <see langword="null"/> when it may, or when none was asked.</param>
public record SelectableRehearsals(IReadOnlyList<string> Rehearsals, string OverridePermission, string? Refusal = null);
