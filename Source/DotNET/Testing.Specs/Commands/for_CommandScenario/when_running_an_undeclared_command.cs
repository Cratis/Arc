// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Testing.for_CommandScenario;

public class when_running_an_undeclared_command
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task should_apply_the_scenario_authentication_baseline(bool chooseAnonymousCaller, bool requireAuthentication, bool allowed)
    {
        await using var scenario = new CommandScenario<NamedWork>();
        if (chooseAnonymousCaller)
        {
            scenario.Unauthenticated();
        }

        if (requireAuthentication)
        {
            scenario.Services.Configure<ArcOptions>(options => options.RequireAuthenticationByDefault = true);
        }

        var result = await scenario.Execute(new NamedWork("Work"), TestContext.Current.CancellationToken);

        result.IsAuthorized.ShouldEqual(allowed);
        result.IsSuccess.ShouldEqual(allowed);
    }
}
