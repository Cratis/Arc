// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Cratis.Arc.Http;
using Cratis.Arc.Introspection;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Tenancy;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Identity;

/// <summary>
/// Maps identity provider endpoints using the provided endpoint mapper.
/// </summary>
public static class IdentityEndpointMapper
{
    const string GetIdentityDetailsSchemaEndpointName = "GetIdentityDetailsSchema";
    const string GetIdentityDetailsEndpointName = "GetIdentityDetails";
    const string GetUsersEndpointName = "GetUsers";
    const string GetTenantsEndpointName = "GetTenants";
    const string GetDevelopmentContextEndpointName = "GetDevelopmentContext";

    /// <summary>
    /// Maps the identity provider endpoint.
    /// </summary>
    /// <param name="mapper">The <see cref="IEndpointMapper"/> to use.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <remarks>
    /// The identity discovery endpoints - <c>/.cratis/users</c>, <c>/.cratis/tenants</c> and
    /// <c>/.cratis/identity-details/schema</c> - follow <see cref="IntrospectionOptions"/>: anonymous in Development and
    /// authenticated elsewhere unless configured otherwise, and unmapped when <see cref="IntrospectionOptions.IdentityDiscovery"/>
    /// is false. <c>/.cratis/me</c> is always mapped anonymously and answers
    /// for the caller itself.
    /// </remarks>
    /// <exception cref="InvalidIntrospectionConfiguration">The discovery exposure settings are invalid, or authentication is explicitly required and the host cannot enforce it.</exception>
    public static void MapIdentityProviderEndpoint(this IEndpointMapper mapper, IServiceProvider serviceProvider)
    {
        var serviceProviderIsService = serviceProvider.GetService<IServiceProviderIsService>();
        var hasIdentityDetailsProvider = serviceProviderIsService?.IsService(typeof(IProvideIdentityDetails)) == true;
        MapDiscoveryEndpoints(mapper, serviceProvider);
        mapper.MapRehearsalSelectionEndpoint(serviceProvider);

        if (!hasIdentityDetailsProvider)
        {
            return;
        }

        if (mapper.EndpointExists(GetIdentityDetailsEndpointName))
        {
            return;
        }

        var metadata = new EndpointMetadata(
            GetIdentityDetailsEndpointName,
            "Get current user identity details",
            ["Cratis Identity"],
            AllowAnonymous: true);

        mapper.MapGet(
            "/.cratis/me",
            async context =>
            {
                context.SetNoStoreResponseHeaders();
                var identityProvider = context.RequestServices.GetRequiredService<IIdentityProvider>();
                var result = await identityProvider.Get();

                if (!result.IsAuthenticated)
                {
                    IdentityProvider.ExpireLegacyCookie(context);
                    context.StatusCode = 401;
                    return;
                }

                if (!result.IsAuthorized)
                {
                    IdentityProvider.ExpireLegacyCookie(context);
                    context.StatusCode = 403;
                    return;
                }

                await identityProvider.SetCookieForHttpResponse(result);
            },
            metadata);
    }

    static void MapDiscoveryEndpoints(IEndpointMapper mapper, IServiceProvider serviceProvider)
    {
        var discovery = serviceProvider.GetService<IOptions<ArcOptions>>()?.Value.Introspection ?? new IntrospectionOptions();
        DiscoveryExposure.ThrowIfInvalid(discovery);
        if (!discovery.IdentityDiscovery)
        {
            return;
        }

        if (mapper is IIntrospectionExposureGuard guard && guard.TryDeferMapping(services => MapDiscoveryEndpoints(mapper, services)))
        {
            return;
        }

        var logger = serviceProvider.GetService<ILoggerFactory>()?.CreateLogger(typeof(IdentityEndpointMapper).FullName!);
        var access = DiscoveryExposure.Resolve(mapper, discovery, serviceProvider, logger);
        if (access != DiscoveryAccess.Unavailable && !mapper.EndpointExists(GetIdentityDetailsSchemaEndpointName))
        {
            var schemaMetadata = DiscoveryExposure.MetadataFor(
                access,
                discovery,
                GetIdentityDetailsSchemaEndpointName,
                "Get current user identity details schema",
                "Cratis Identity",
                typeof(JsonNode));

            mapper.MapGet(
                "/.cratis/identity-details/schema",
                async context =>
                {
                    var identityDetailsProvider = context.RequestServices.GetService<IProvideIdentityDetails>();
                    if (identityDetailsProvider is null)
                    {
                        await context.WriteResponseAsJson(new JsonObject(), typeof(JsonObject), context.RequestAborted);
                        return;
                    }

                    var detailsType = identityDetailsProvider.GetType()
                        .GetInterfaces()
                        .FirstOrDefault(_ => _.IsGenericType && _.GetGenericTypeDefinition() == typeof(IProvideIdentityDetails<>))
                        ?.GetGenericArguments()
                        .SingleOrDefault() ?? typeof(object);

                    var jsonSerializerOptions = new JsonSerializerOptions(context.RequestServices.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions);
                    jsonSerializerOptions.TypeInfoResolver ??= JsonSerializerOptionsConfiguration.ReflectionResolver;
                    var schema = jsonSerializerOptions.GetJsonSchemaAsNode(detailsType);
                    await context.WriteResponseAsJson(schema, schema.GetType(), context.RequestAborted);
                },
                schemaMetadata);
        }

        MapUsersEndpoint(mapper, access, discovery);
        MapTenantsEndpoint(mapper, access, discovery);
        MapDevelopmentContextEndpoint(mapper, access, discovery);
    }

    static void MapDevelopmentContextEndpoint(IEndpointMapper mapper, DiscoveryAccess access, IntrospectionOptions discovery)
    {
        if (access == DiscoveryAccess.Unavailable || mapper.EndpointExists(GetDevelopmentContextEndpointName))
        {
            return;
        }

        var metadata = DiscoveryExposure.MetadataFor(access, discovery, GetDevelopmentContextEndpointName, "Get the development context", "Cratis Development", typeof(DevelopmentContext));

        mapper.MapGet(
            "/.cratis/context",
            async context =>
            {
                context.SetNoStoreResponseHeaders();
                var options = context.RequestServices.GetService<IOptions<ArcOptions>>()?.Value ?? new ArcOptions();
                var tenancy = options.Tenancy;
                var tenantHeader = tenancy.ResolverType == TenantResolverType.Header && !string.IsNullOrWhiteSpace(tenancy.HttpHeader) ? tenancy.HttpHeader : null;
                var development = options.DevelopmentContext;
                var response = new DevelopmentContext(
                    tenantHeader,
                    development.ReplaceIdentityHeaders,
                    development.Headers.Where(_ => !string.IsNullOrWhiteSpace(_.Name)).ToArray());

                await context.WriteResponseAsJson(response, typeof(DevelopmentContext), context.RequestAborted);
            },
            metadata);
    }

    static void MapUsersEndpoint(IEndpointMapper mapper, DiscoveryAccess access, IntrospectionOptions discovery)
    {
        if (access == DiscoveryAccess.Unavailable || mapper.EndpointExists(GetUsersEndpointName))
        {
            return;
        }

        var metadata = DiscoveryExposure.MetadataFor(access, discovery, GetUsersEndpointName, "Get development users", "Cratis Development", typeof(IEnumerable<User>));

        mapper.MapGet(
            "/.cratis/users",
            async context =>
            {
                context.SetNoStoreResponseHeaders();
                var users = new List<User>();
                if (context.RequestServices.GetService<IInstancesOf<ICanProvideUsers>>() is IInstancesOf<ICanProvideUsers> providers)
                {
                    foreach (var provider in providers)
                    {
                        users.AddRange(await provider.Provide());
                    }
                }

                await context.WriteResponseAsJson(users, typeof(IEnumerable<User>), context.RequestAborted);
            },
            metadata);
    }

    static void MapTenantsEndpoint(IEndpointMapper mapper, DiscoveryAccess access, IntrospectionOptions discovery)
    {
        if (access == DiscoveryAccess.Unavailable || mapper.EndpointExists(GetTenantsEndpointName))
        {
            return;
        }

        var metadata = DiscoveryExposure.MetadataFor(access, discovery, GetTenantsEndpointName, "Get development tenants", "Cratis Development", typeof(IEnumerable<Tenant>));

        mapper.MapGet(
            "/.cratis/tenants",
            async context =>
            {
                context.SetNoStoreResponseHeaders();
                var tenants = new List<Tenant>();
                if (context.RequestServices.GetService<IInstancesOf<ICanProvideTenants>>() is IInstancesOf<ICanProvideTenants> providers)
                {
                    foreach (var provider in providers)
                    {
                        tenants.AddRange(await provider.Provide());
                    }
                }

                await context.WriteResponseAsJson(tenants, typeof(IEnumerable<Tenant>), context.RequestAborted);
            },
            metadata);
    }
}
