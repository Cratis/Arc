// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ControllerBased.for_controller_action_discovery;

public class when_a_parameter_uses_caller_identity : Specification
{
    ServiceProvider _services;
    Exception? _error;

    void Establish()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers(options => options.AddCQRS()).ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new ControllerFeatureForSpec());
        });
        _services = services.BuildServiceProvider();
    }

    void Because() => _error = Catch.Exception(() =>
    {
        _ = _services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors;
    });

    [Fact] void should_reject_the_action_during_discovery() => _error.ShouldBeOfExactType<InvalidOperationException>();

    void Destroy() => _services.Dispose();

    class ControllerFeatureForSpec : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
            feature.Controllers.Add(typeof(CallerIdentityController).GetTypeInfo());
    }

    [NonController]
    public class CallerIdentityController : ControllerBase
    {
        [HttpGet("caller-identity")]
        public string Query([CallerIdentity(CallerIdentityPart.Id)] string callerId) => callerId;
    }
}
