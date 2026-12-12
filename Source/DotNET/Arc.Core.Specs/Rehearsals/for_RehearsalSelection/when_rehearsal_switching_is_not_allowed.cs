// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection;

public class when_rehearsal_switching_is_not_allowed : Specification
{
    RehearsalSelection _selection;
    SelectableRehearsals _result;

    void Establish()
    {
        var policy = Substitute.For<ISwitchingPolicy>();
        policy.CanSelectRehearsal(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>()).Returns(true);
        var rehearsals = new DeclaredRehearsals([new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default)]);
        _selection = new(rehearsals, policy, Options.Create(new ArcOptions()));
    }

    async Task Because() => _result = await _selection.For(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs")));

    [Fact] void should_list_no_rehearsals() => _result.Rehearsals.ShouldBeEmpty();
    [Fact] void should_not_offer_the_confirmation_endpoint() => RehearsalSelection.IsOffered(new SwitchingOptions()).ShouldBeFalse();
}
