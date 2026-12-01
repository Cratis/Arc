// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_checking_mvc_authorization;

public class with_a_fallback_policy
{
    [Theory]
    [InlineData(true, false, false, false, false, true)]
    [InlineData(true, false, false, true, false, false)]
    [InlineData(true, false, true, false, false, false)]
    [InlineData(true, true, false, false, false, false)]
    [InlineData(true, true, false, true, false, false)]
    [InlineData(true, false, true, true, false, false)]
    [InlineData(false, false, false, false, false, false)]
    [InlineData(true, true, false, false, true, true)]
    [InlineData(false, false, true, false, true, true)]
    public async Task should_only_require_mvc_for_what_the_transport_does_not_enforce(bool hasFallbackPolicy, bool transportAppliesFallback, bool allowsAnonymous, bool authorized, bool hasMvcFilter, bool expected)
    {
        var method = typeof(OpenController).GetMethod(authorized ? nameof(OpenController.Secured) : nameof(OpenController.Read))!;
        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(OpenController).GetTypeInfo(),
            MethodInfo = method,
            ActionName = method.Name,
            ControllerName = nameof(OpenController),
            FilterDescriptors = []
        };
        var metadata = new List<object> { descriptor };
        if (authorized)
        {
            var authorize = method.GetCustomAttribute<AuthorizeAttribute>()!;
            descriptor.EndpointMetadata = [authorize];
            metadata.Add(authorize);
        }

        if (allowsAnonymous)
        {
            metadata.Add(new AllowAnonymousAttribute());
        }

        if (hasMvcFilter)
        {
            descriptor.FilterDescriptors.Add(new FilterDescriptor(new MvcAuthorizationFilter(), FilterScope.Action));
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

        ((IMvcAuthorizedQueryTarget)performer).RequiresMvcAuthorization(services, transportAppliesFallback).ShouldEqual(expected);
    }

    public class MvcAuthorizationFilter : IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context) => Task.CompletedTask;
    }

    public class OpenController : ControllerBase
    {
        [HttpGet]
        public string Read() => "open";

        [HttpGet]
        [Authorize(Policy = "Secure")]
        public string Secured() => "secured";
    }
}
