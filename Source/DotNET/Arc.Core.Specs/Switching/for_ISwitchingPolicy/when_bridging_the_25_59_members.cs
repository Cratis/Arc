// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Switching.for_ISwitchingPolicy;

#pragma warning disable CS0618 // Exercises the members kept for 25.59 callers

/// <summary>
/// Callers compiled against 25.59 and earlier ask CanSelectRehearsal and OverridePermissionFor(principal); a current policy answers
/// them through AccessTo, allowing only a selectable rehearsal, and grants no overrides without a rehearsal.
/// </summary>
public class when_bridging_the_25_59_members : Specification
{
    static readonly ClaimsPrincipal _caller = new(new ClaimsIdentity([new Claim("sub", "user")], "specs"));
    static readonly RehearsalDefinition _rehearsal = new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);

    [Theory]
    [InlineData(RehearsalAccess.Selectable, true)]
    [InlineData(RehearsalAccess.NotAvailable, false)]
    [InlineData(RehearsalAccess.Forbidden, false)]
    async Task should_answer_a_25_59_caller_from_a_current_policy(RehearsalAccess access, bool expected) =>
        (await ((ISwitchingPolicy)new CurrentPolicy(access)).CanSelectRehearsal(_caller, _rehearsal)).ShouldEqual(expected);

    [Fact]
    async Task should_grant_a_25_59_caller_no_overrides_without_a_rehearsal() =>
        (await ((ISwitchingPolicy)new CurrentPolicy(RehearsalAccess.Selectable)).OverridePermissionFor(_caller)).ShouldEqual(AvailabilityOverridePermission.None);

    sealed class CurrentPolicy(RehearsalAccess access) : ISwitchingPolicy
    {
        public ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) => ValueTask.FromResult(access);

        public ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(AvailabilityOverridePermission.Widen);
    }
}
