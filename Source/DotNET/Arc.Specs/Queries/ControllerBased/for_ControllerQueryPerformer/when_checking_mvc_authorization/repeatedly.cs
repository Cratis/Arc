// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_checking_mvc_authorization;

public class repeatedly
{
    [Fact]
    public async Task should_scan_the_endpoints_once_and_return_the_same_answer()
    {
        var method = typeof(OpenController).GetMethod(nameof(OpenController.Read))!;
        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(OpenController).GetTypeInfo(),
            MethodInfo = method,
            ActionName = method.Name,
            ControllerName = nameof(OpenController),
            FilterDescriptors = []
        };
        var endpoint = new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/open"), 0, new EndpointMetadataCollection(descriptor), null);
        var source = new CountingEndpointDataSource(endpoint);
        var services = new ServiceCollection().AddSingleton<EndpointDataSource>(source).AddAuthorization().BuildServiceProvider();
        await using var _ = services;
        var performer = (IMvcAuthorizedQueryTarget)new ControllerQueryPerformer(descriptor, Substitute.For<IServiceProviderIsService>(), Substitute.For<Cratis.Arc.Authorization.IAuthorizationEvaluator>());

        var first = performer.RequiresMvcAuthorization(services, transportAppliesFallback: true);
        var second = performer.RequiresMvcAuthorization(services, transportAppliesFallback: true);

        (first, second, source.Reads).ShouldEqual((false, false, 1));
    }

    public class OpenController : ControllerBase
    {
        [HttpGet]
        public string Read() => "open";
    }

    sealed class CountingEndpointDataSource(Endpoint endpoint) : EndpointDataSource
    {
        public int Reads { get; private set; }

        public override IReadOnlyList<Endpoint> Endpoints
        {
            get
            {
                Reads++;
                return [endpoint];
            }
        }

        public override IChangeToken GetChangeToken() => new CancellationChangeToken(CancellationToken.None);
    }
}
