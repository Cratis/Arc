// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_checking_mvc_authorization;

public class with_a_fallback_policy
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public async Task should_require_mvc_unless_the_action_allows_anonymous(bool hasFallbackPolicy, bool allowsAnonymous, bool expected)
    {
        var method = typeof(OpenController).GetMethod(nameof(OpenController.Read))!;
        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(OpenController).GetTypeInfo(),
            MethodInfo = method,
            ActionName = nameof(OpenController.Read),
            ControllerName = nameof(OpenController)
        };
        var metadata = new List<object> { descriptor };
        if (allowsAnonymous)
        {
            metadata.Add(new AllowAnonymousAttribute());
        }

        var endpoint = new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/open"), 0, new EndpointMetadataCollection(metadata), null);
        var services = new ServiceCollection()
            .AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(endpoint))
            .AddAuthorization(options =>
            {
                if (hasFallbackPolicy)
                {
                    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                }
            })
            .BuildServiceProvider();
        await using var _ = services;
        var performer = new ControllerQueryPerformer(descriptor, Substitute.For<IServiceProviderIsService>(), Substitute.For<Cratis.Arc.Authorization.IAuthorizationEvaluator>());

        ((IMvcAuthorizedQueryTarget)performer).RequiresMvcAuthorization(services).ShouldEqual(expected);
    }

    public class OpenController : ControllerBase
    {
        [HttpGet]
        public string Read() => "open";
    }
}
