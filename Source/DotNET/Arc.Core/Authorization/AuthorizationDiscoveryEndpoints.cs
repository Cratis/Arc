// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Introspection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Maps <c>GET /.cratis/authorization</c>, which tooling reads to learn the roles the application declares and what each command and query requires.
/// </summary>
/// <remarks>
/// It is a discovery endpoint: anonymous in Development and authenticated, with the introspection roles, elsewhere. The answer is the
/// <see cref="AuthorizationManifest"/>: the declared roles, in order by name, and the roles, policies and scopes of every command and query.
/// </remarks>
public class AuthorizationDiscoveryEndpoints : IDiscoveryEndpointContributor
{
    /// <summary>
    /// The route that reports the authorization the application declares.
    /// </summary>
    public const string Route = "/.cratis/authorization";

    const string EndpointName = "GetAuthorizationManifest";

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
                var manifest = context.RequestServices.GetService<IAuthorizationManifest>()?.Current ?? AuthorizationManifest.Empty;
                await context.WriteResponseAsJson(manifest, typeof(AuthorizationManifest), context.RequestAborted);
            },
            metadata.For(EndpointName, "Read the roles the application declares and what each command and query requires", "Cratis Authorization", typeof(AuthorizationManifest)));
    }
}
