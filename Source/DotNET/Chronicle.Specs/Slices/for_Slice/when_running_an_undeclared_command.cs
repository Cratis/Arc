// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Chronicle.Commands.for_CommandScenario;
using Cratis.Arc.Chronicle.Testing.Slices;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Slices.for_Slice;

public class when_running_an_undeclared_command
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task should_apply_the_scenario_authentication_baseline(bool chooseAnonymousCaller, bool requireAuthentication, bool allowed)
    {
        await using var slice = new Slice<SettleLedger>(new SettleLedger(EventSourceId.New()));
        slice.GivenEvents(new LedgerCredited(42m));
        if (chooseAnonymousCaller)
        {
            slice.GivenCaller(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        if (requireAuthentication)
        {
            slice.Scenario.Services.Configure<ArcOptions>(options => options.RequireAuthenticationByDefault = true);
        }

        var outcome = await slice.Run();

        if (allowed)
        {
            outcome.ShouldBeSuccessful();
            await outcome.ShouldHaveAppendedEventsInOrder(new LedgerSettled(42m));
        }
        else
        {
            outcome.ShouldBeDenied();
            await outcome.ShouldNotHaveAppendedEvents();
        }
    }
}
