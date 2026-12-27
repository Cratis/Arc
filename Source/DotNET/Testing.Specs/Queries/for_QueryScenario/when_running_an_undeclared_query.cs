// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Testing.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Testing.for_QueryScenario;

public class when_running_an_undeclared_query
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task should_apply_the_scenario_authentication_baseline(bool chooseAnonymousCaller, bool requireAuthentication, bool allowed)
    {
        await using var scenario = new QueryScenario<ScenarioReadModel>();
        if (chooseAnonymousCaller)
        {
            var principal = Substitute.For<ICurrentPrincipalAccessor>();
            principal.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity()));
            scenario.Services.AddSingleton(principal);
        }

        if (requireAuthentication)
        {
            scenario.Services.Configure<ArcOptions>(options => options.RequireAuthenticationByDefault = true);
        }

        var result = await scenario.Perform(nameof(ScenarioReadModel.Undeclared), cancellationToken: TestContext.Current.CancellationToken);

        result.IsAuthorized.ShouldEqual(allowed);
        result.IsSuccess.ShouldEqual(allowed);
    }
}
