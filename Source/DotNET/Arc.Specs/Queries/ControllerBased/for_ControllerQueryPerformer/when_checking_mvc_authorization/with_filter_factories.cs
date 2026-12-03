// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_checking_mvc_authorization;

public class with_filter_factories
{
    [Theory]
    [InlineData(nameof(ResponseCacheAttribute), false)]
    [InlineData(nameof(RequestSizeLimitAttribute), false)]
    [InlineData(nameof(AutoValidateAntiforgeryTokenAttribute), false)]
    [InlineData(nameof(HarmlessFilter), false)]
    [InlineData(nameof(ServiceFilterAttribute), true)]
    [InlineData(nameof(TypeFilterAttribute), true)]
    [InlineData(nameof(UnknownFilterFactory), true)]
    [InlineData(nameof(MiddlewareFilterAttribute), true)]
    public async Task should_only_require_mvc_for_filters_that_may_authorize(string filterName, bool expected)
    {
        var filter = CreateFilter(filterName);
        var method = typeof(OpenController).GetMethod(nameof(OpenController.Read))!;
        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(OpenController).GetTypeInfo(),
            MethodInfo = method,
            ActionName = method.Name,
            ControllerName = nameof(OpenController),
            FilterDescriptors = [new FilterDescriptor(filter, FilterScope.Action)]
        };
        var endpoint = new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/open"), 0, new EndpointMetadataCollection(descriptor), null);
        var services = new ServiceCollection()
            .AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(endpoint))
            .AddAuthorization()
            .BuildServiceProvider();
        await using var _ = services;
        var performer = new ControllerQueryPerformer(descriptor, Substitute.For<IServiceProviderIsService>(), Substitute.For<Cratis.Arc.Authorization.IAuthorizationEvaluator>());

        ((IMvcAuthorizedQueryTarget)performer).RequiresMvcAuthorization(services, transportAppliesFallback: true).ShouldEqual(expected);
    }

    static IFilterMetadata CreateFilter(string name) => name switch
    {
        nameof(ResponseCacheAttribute) => new ResponseCacheAttribute(),
        nameof(RequestSizeLimitAttribute) => new RequestSizeLimitAttribute(1024),
        nameof(AutoValidateAntiforgeryTokenAttribute) => new AutoValidateAntiforgeryTokenAttribute(),
        nameof(HarmlessFilter) => new ServiceFilterAttribute(typeof(HarmlessFilter)),
        nameof(ServiceFilterAttribute) => new ServiceFilterAttribute(typeof(AuthorizingFilter)),
        nameof(TypeFilterAttribute) => new TypeFilterAttribute(typeof(AuthorizingFilter)),
        nameof(MiddlewareFilterAttribute) => new MiddlewareFilterAttribute(typeof(AuthorizingFilter)),
        _ => new UnknownFilterFactory()
    };

    public class OpenController : ControllerBase
    {
        [HttpGet]
        public string Read() => "open";
    }

    public class HarmlessFilter : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
        }

        public void OnActionExecuted(ActionExecutedContext context)
        {
        }
    }

    public class AuthorizingFilter : IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context) => Task.CompletedTask;
    }

    public class UnknownFilterFactory : IFilterFactory
    {
        public bool IsReusable => false;

        public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) => new HarmlessFilter();
    }
}
