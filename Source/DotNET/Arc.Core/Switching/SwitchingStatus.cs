// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents what the caller can switch, as <c>/.cratis/me</c> reports it.
/// </summary>
/// <param name="Tenant">Whether the tenant can be switched; one of <see cref="SwitchingStates"/>.</param>
/// <param name="Rehearsal">Whether the rehearsal can be switched; one of <see cref="SwitchingStates"/>.</param>
/// <param name="User">Whether the user can be switched; one of <see cref="SwitchingStates"/>. Never selectable outside Development.</param>
/// <param name="Overrides">How far the caller may override availability: <c>none</c>, <c>narrow</c> or <c>widen</c>.</param>
public record SwitchingStatus(string Tenant, string Rehearsal, string User, string Overrides);
