// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching.for_SwitchingPolicy.given;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Switching.for_SwitchingPolicy;

public class when_deciding_for_a_caller
{
    [Theory]
    [InlineData(false, false, true, true, true, RehearsalAccess.Forbidden)]
    [InlineData(true, false, true, true, true, RehearsalAccess.Selectable)]
    [InlineData(true, false, false, true, true, RehearsalAccess.NotAvailable)]
    [InlineData(false, true, true, true, true, RehearsalAccess.Selectable)]
    [InlineData(false, true, true, false, true, RehearsalAccess.Forbidden)]
    [InlineData(true, true, true, true, true, RehearsalAccess.Selectable)]
    [InlineData(true, true, false, false, true, RehearsalAccess.NotAvailable)]
    [InlineData(true, true, true, false, true, RehearsalAccess.Forbidden)]
    [InlineData(true, false, true, true, false, RehearsalAccess.Forbidden)]
    [InlineData(false, true, true, true, false, RehearsalAccess.Forbidden)]
    public async Task should_check_availability_first_then_authorization(bool availability, bool policy, bool available, bool authorized, bool authenticated, RehearsalAccess expected) =>
        (await a_switching_policy.With(available, authorized).AccessTo(a_switching_policy.Caller(authenticated), a_switching_policy.Rehearsal(availability, policy), TestContext.Current.CancellationToken)).ShouldEqual(expected);

    [Fact]
    public async Task should_let_everyone_select_any_rehearsal_on_a_development_host() =>
        (await a_switching_policy.With(false, false, Environments.Development).AccessTo(a_switching_policy.Caller(false), a_switching_policy.Rehearsal(false, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.Selectable);

    [Fact]
    public async Task should_evaluate_the_gates_as_in_production()
    {
        var policy = a_switching_policy.With(true, true, Environments.Production, out var rehearsals);
        await policy.AccessTo(a_switching_policy.Caller(true), a_switching_policy.Rehearsal(true, true), TestContext.Current.CancellationToken);
        rehearsals.Received(1).Enter(null);
    }

    [Theory]
    [InlineData(AvailabilityOverridePermission.Narrow, true, false, true, true, AvailabilityOverridePermission.Narrow)]
    [InlineData(AvailabilityOverridePermission.Widen, true, true, true, true, AvailabilityOverridePermission.Widen)]
    [InlineData(AvailabilityOverridePermission.Widen, true, false, false, true, AvailabilityOverridePermission.None)]
    [InlineData(AvailabilityOverridePermission.Widen, false, true, true, false, AvailabilityOverridePermission.None)]
    [InlineData(AvailabilityOverridePermission.Widen, false, false, true, true, AvailabilityOverridePermission.None)]
    [InlineData(AvailabilityOverridePermission.None, true, true, true, true, AvailabilityOverridePermission.None)]
    public async Task should_give_the_override_permission_only_to_callers_passing_the_overrides_gates(AvailabilityOverridePermission declared, bool availability, bool policy, bool available, bool authorized, AvailabilityOverridePermission expected) =>
        (await a_switching_policy.With(available, authorized).OverridePermissionFor(a_switching_policy.Caller(true), a_switching_policy.Rehearsal(true, true, declared, availability, policy), TestContext.Current.CancellationToken)).ShouldEqual(expected);

    [Fact]
    public async Task should_let_everyone_override_both_ways_on_a_development_host() =>
        (await a_switching_policy.With(false, false, Environments.Development).OverridePermissionFor(a_switching_policy.Caller(false), a_switching_policy.Rehearsal(false, false), TestContext.Current.CancellationToken)).ShouldEqual(AvailabilityOverridePermission.Widen);
}
