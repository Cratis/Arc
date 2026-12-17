// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching.for_SwitchingPolicy.given;

namespace Cratis.Arc.Switching.for_SwitchingPolicy;

public class when_the_override_gates_accept_different_principals : Specification
{
    ClaimsPrincipal _caller;
    SwitchingPolicy _policy;
    AvailabilityOverridePermission _permission;

    void Establish()
    {
        _caller = a_switching_policy.Caller(true, "request-user");
        var selected = a_switching_policy.Caller(true, "policy-user");
        _policy = a_switching_policy.WithPrincipals(selected, _caller, selected);
    }

    async Task Because() => _permission = await _policy.OverridePermissionFor(
        _caller,
        a_switching_policy.Rehearsal(true, true, AvailabilityOverridePermission.Widen, true, true),
        TestContext.Current.CancellationToken);

    [Fact] void should_not_grant_override_permission() => _permission.ShouldEqual(AvailabilityOverridePermission.None);
}
