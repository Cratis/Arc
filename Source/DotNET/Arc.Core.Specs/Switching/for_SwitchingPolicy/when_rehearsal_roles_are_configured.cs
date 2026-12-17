// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching.for_SwitchingPolicy.given;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Switching.for_SwitchingPolicy;

#pragma warning disable CS0618 // Exercises the setting kept for 25.59 configuration
public class when_rehearsal_roles_are_configured
{
    static readonly ArcOptions _options = new() { Switching = new() { RehearsalRoles = "Admin, Tester" } };

    [Fact]
    public async Task should_forbid_a_caller_passing_the_gates_without_one_of_the_roles() =>
        (await a_switching_policy.With(true, true, _options).AccessTo(a_switching_policy.CallerInRole("Reader"), a_switching_policy.Rehearsal(true, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.Forbidden);

    [Fact]
    public async Task should_let_a_caller_passing_the_gates_with_one_of_the_roles_select_it() =>
        (await a_switching_policy.With(true, true, _options).AccessTo(a_switching_policy.CallerInRole("Tester"), a_switching_policy.Rehearsal(true, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.Selectable);

    [Fact]
    public async Task should_not_open_a_rehearsal_whose_gates_refuse_the_caller() =>
        (await a_switching_policy.With(false, true, _options).AccessTo(a_switching_policy.CallerInRole("Tester"), a_switching_policy.Rehearsal(true, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.NotAvailable);

    [Fact]
    public async Task should_not_open_a_rehearsal_without_declared_gates() =>
        (await a_switching_policy.With(true, true, _options).AccessTo(a_switching_policy.CallerInRole("Tester"), a_switching_policy.Rehearsal(false, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.Forbidden);

    [Fact]
    public async Task should_keep_a_development_host_open() =>
        (await a_switching_policy.With(false, false, _options, Environments.Development).AccessTo(a_switching_policy.Caller(false), a_switching_policy.Rehearsal(false, false), TestContext.Current.CancellationToken)).ShouldEqual(RehearsalAccess.Selectable);
}
