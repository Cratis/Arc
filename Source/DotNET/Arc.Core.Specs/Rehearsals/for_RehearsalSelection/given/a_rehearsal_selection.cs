// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection.given;

public class a_rehearsal_selection : Specification
{
    protected ISwitchingPolicy _policy;
    protected ArcOptions _options;
    protected RehearsalSelection _selection;
    protected ClaimsPrincipal _caller;

    void Establish()
    {
        _policy = Substitute.For<ISwitchingPolicy>();
        _policy.AccessTo(Arg.Any<ClaimsPrincipal>(), Arg.Is<RehearsalDefinition>(_ => _.Name.Value == "Staging"), Arg.Any<CancellationToken>()).Returns(RehearsalAccess.Selectable);
        _policy.AccessTo(Arg.Any<ClaimsPrincipal>(), Arg.Is<RehearsalDefinition>(_ => _.Name.Value == "Demo"), Arg.Any<CancellationToken>()).Returns(RehearsalAccess.NotAvailable);
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(AvailabilityOverridePermission.Narrow);
        var rehearsals = new DeclaredRehearsals(
        [
            new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default),
            new RehearsalDefinition("Demo", string.Empty, [], [], RehearsalChronicleSettings.Default)
        ]);
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        _options = new ArcOptions { Switching = new() { AllowRehearsalSwitching = true } };
        _selection = new(rehearsals, _policy, Options.Create(_options), environment);
        _caller = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs"));
    }
}
