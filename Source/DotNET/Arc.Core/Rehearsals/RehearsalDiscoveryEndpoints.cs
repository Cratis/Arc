// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Introspection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Maps <c>GET /.cratis/rehearsals</c>, which lists the declared rehearsals and their presets for tooling.
/// </summary>
/// <remarks>
/// It is a discovery endpoint: anonymous in Development and authenticated, with the introspection roles, elsewhere.
/// </remarks>
public class RehearsalDiscoveryEndpoints : IDiscoveryEndpointContributor
{
    /// <summary>
    /// The route listing the declared rehearsals.
    /// </summary>
    public const string Route = "/.cratis/rehearsals";

    const string EndpointName = "GetRehearsals";

    /// <inheritdoc/>
    public void Map(IEndpointMapper mapper, DiscoveryEndpointMetadata metadata)
    {
        if (mapper.EndpointExists(EndpointName))
        {
            return;
        }

        mapper.MapGet(
            Route,
            async context =>
            {
                context.SetNoStoreResponseHeaders();
                var rehearsals = context.RequestServices.GetService<IRehearsals>()?.All ?? [];
                var models = rehearsals.Select(RehearsalModel.From).ToArray();
                await context.WriteResponseAsJson(models, typeof(RehearsalModel[]), context.RequestAborted);
            },
            metadata.For(EndpointName, "List the rehearsals the application declares and their presets", "Cratis Rehearsals", typeof(RehearsalModel[])));
    }
}
