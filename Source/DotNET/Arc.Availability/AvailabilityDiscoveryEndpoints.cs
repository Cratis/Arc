// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Http;
using Cratis.Arc.Introspection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Availability;

/// <summary>
/// Maps <c>GET /.cratis/availability/model</c>, which tooling reads to show what the application declares and to encode overrides.
/// </summary>
/// <remarks>
/// It is a discovery endpoint: anonymous in Development and authenticated, with the introspection roles, elsewhere. Overrides are not
/// switched on the server: a caller sends its own with every request in the <c>x-cratis-availability-overrides</c> header.
/// </remarks>
public class AvailabilityDiscoveryEndpoints : IDiscoveryEndpointContributor
{
    /// <summary>
    /// The route that reports what the application declares and what the current request switches.
    /// </summary>
    public const string ModelRoute = "/.cratis/availability/model";

    const string ModelEndpointName = "IntrospectAvailabilityModel";
    const string Tag = "Cratis Availability";

    /// <inheritdoc/>
    public void Map(IEndpointMapper mapper, DiscoveryEndpointMetadata metadata)
    {
        if (mapper.EndpointExists(ModelEndpointName))
        {
            return;
        }

        mapper.MapGet(
            ModelRoute,
            async context =>
            {
                var services = context.RequestServices;
                var model = AvailabilityModel.From(
                    services.GetService<AvailabilityLayers>()?.Overrides ?? AvailabilityOverrides.None,
                    services.GetService<IDeclaredAudiences>(),
                    services.GetService<IAvailabilityManifest>(),
                    services.GetService<AvailabilityOverrideManifests>()?.Current ?? AvailabilityOverrideManifest.Empty);
                await context.WriteResponseAsJson(model, typeof(AvailabilityModel), context.RequestAborted);
            },
            metadata.For(ModelEndpointName, "Read the availability declared by the application and what the request switches", Tag, typeof(AvailabilityModel)));
    }
}
