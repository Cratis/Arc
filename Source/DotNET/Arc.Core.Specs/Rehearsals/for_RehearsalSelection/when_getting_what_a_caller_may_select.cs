// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection;

public class when_getting_what_a_caller_may_select : Specification
{
    ISwitchingPolicy _policy;
    RehearsalSelection _selection;
    SelectableRehearsals _result;

    void Establish()
    {
        _policy = Substitute.For<ISwitchingPolicy>();
        _policy.CanSelectRehearsal(Arg.Any<ClaimsPrincipal>(), Arg.Is<RehearsalDefinition>(_ => _.Name.Value == "Staging")).Returns(true);
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>()).Returns(AvailabilityOverridePermission.Narrow);
        var rehearsals = new DeclaredRehearsals(
        [
            new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default),
            new RehearsalDefinition("Demo", string.Empty, [], [], RehearsalChronicleSettings.Default)
        ]);
        _selection = new(rehearsals, _policy, Options.Create(new ArcOptions { Switching = new() { AllowRehearsalSwitching = true } }));
    }

    async Task Because() => _result = await _selection.For(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs")));

    [Fact] void should_list_only_the_rehearsals_the_policy_allows() => _result.Rehearsals.ShouldContainOnly("Staging");
    [Fact] void should_report_the_override_permission() => _result.OverridePermission.ShouldEqual("narrow");
}
