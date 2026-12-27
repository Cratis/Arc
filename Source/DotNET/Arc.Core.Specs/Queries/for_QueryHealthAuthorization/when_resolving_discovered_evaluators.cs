// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Queries.for_QueryHealthAuthorization;

[Collection("UsesCurrentDirectory")]
public class when_resolving_discovered_evaluators
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("Development", true)]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    [InlineData("Production", false)]
    public void should_keep_health_access_independent_of_the_baseline(string? environmentName, bool requireAuthenticationByDefault)
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.Configure<ArcOptions>(options => options.RequireAuthenticationByDefault = requireAuthenticationByDefault);
        if (environmentName is not null)
        {
            var environment = Substitute.For<IHostEnvironment>();
            environment.EnvironmentName.Returns(environmentName);
            services.AddSingleton(environment);
        }
        services.AddCratisArcCore();
        using var provider = services.BuildServiceProvider();
        (provider.GetService<IHostEnvironment>()?.EnvironmentName).ShouldEqual(environmentName);
        var anonymous = provider.GetRequiredService<IInstancesOf<IAnonymousEvaluator>>().ToArray();
        var attributes = provider.GetRequiredService<IInstancesOf<IAuthorizationAttributeEvaluator>>().ToArray();
        var expectedAnonymous = environmentName is null ? RuntimeEnvironment.IsDevelopment : environmentName == "Development";
        anonymous.OfType<QueryHealthAuthorization>().Single().IsAnonymousAllowed(typeof(QueryHealth)).ShouldEqual(expectedAnonymous);
        attributes.OfType<QueryHealthAuthorization>().Single().GetAuthorizationInfo(typeof(QueryHealth)).HasValue.ShouldEqual(!expectedAnonymous);
        var evaluator = provider.GetRequiredService<IAuthorizationEvaluator>();
        evaluator.IsAuthorized(typeof(string)).ShouldEqual(!requireAuthenticationByDefault);
        var healthMethod = typeof(QueryHealth).GetMethod(nameof(QueryHealth.ObserveHealth))!;
        evaluator.IsAuthorized(healthMethod).ShouldEqual(expectedAnonymous);

        var health = Substitute.For<IQueryPerformer, IAuthorizationQueryTarget>();
        ((IAuthorizationQueryTarget)health).AuthorizationMethod.Returns(healthMethod);
        QueryHealthEndpointAccess.ForQuery(health, provider).ShouldEqual(expectedAnonymous);
    }
}
