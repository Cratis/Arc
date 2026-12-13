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
/// It is a discovery endpoint: anonymous in Development and authenticated, with the introspection roles, elsewhere. Each
/// rehearsal carries the caller's <c>access</c>: <c>selectable</c>, <c>not-available</c> or <c>forbidden</c>.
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
                var selection = context.RequestServices.GetService<RehearsalSelection>();
                var models = new List<RehearsalModel>();
                foreach (var rehearsal in rehearsals)
                {
                    var access = selection is null
                        ? RehearsalAccess.Forbidden
                        : await selection.AccessTo(context.User, rehearsal, context.RequestAborted);
                    models.Add(RehearsalModel.From(rehearsal, access));
                }

                await context.WriteResponseAsJson(models.ToArray(), typeof(RehearsalModel[]), context.RequestAborted);
            },
            metadata.For(EndpointName, "List the rehearsals the application declares, their presets and whether the caller may select them", "Cratis Rehearsals", typeof(RehearsalModel[])));
    }
}
