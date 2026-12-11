// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching.for_SwitchingPolicy;

public class when_deciding_for_a_caller
{
    static readonly RehearsalDefinition _staging = new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);

    [Theory]
    [InlineData(false, null, true, null, false)]
    [InlineData(true, null, true, null, true)]
    [InlineData(true, null, false, null, false)]
    [InlineData(true, "Tester", true, "Tester", true)]
    [InlineData(true, "Tester, Operator", true, "Operator", true)]
    [InlineData(true, "Tester", true, "Reader", false)]
    public async Task should_let_only_authenticated_callers_in_the_roles_select_a_rehearsal(bool allowed, string? roles, bool authenticated, string? role, bool expected) =>
        (await PolicyWith(new() { AllowRehearsalSwitching = allowed, RehearsalRoles = roles }).CanSelectRehearsal(Caller(authenticated, role), _staging)).ShouldEqual(expected);

    [Theory]
    [InlineData(AvailabilityOverridePermission.Narrow, null, true, null, AvailabilityOverridePermission.Narrow)]
    [InlineData(AvailabilityOverridePermission.Widen, "Tester", true, "Tester", AvailabilityOverridePermission.Widen)]
    [InlineData(AvailabilityOverridePermission.Widen, "Tester", true, "Reader", AvailabilityOverridePermission.None)]
    [InlineData(AvailabilityOverridePermission.Widen, null, false, null, AvailabilityOverridePermission.None)]
    public async Task should_give_the_override_permission_only_to_authenticated_callers_in_the_roles(AvailabilityOverridePermission configured, string? roles, bool authenticated, string? role, AvailabilityOverridePermission expected) =>
        (await PolicyWith(new() { OverridePermission = configured, OverrideRoles = roles }).OverridePermissionFor(Caller(authenticated, role))).ShouldEqual(expected);

    static SwitchingPolicy PolicyWith(SwitchingOptions switching) => new(Options.Create(new ArcOptions { Switching = switching }));

    static ClaimsPrincipal Caller(bool authenticated, string? role)
    {
        var claims = role is null ? [] : new[] { new Claim(ClaimTypes.Role, role) };
        return new(authenticated ? new ClaimsIdentity(claims, "specs") : new ClaimsIdentity(claims));
    }
}
