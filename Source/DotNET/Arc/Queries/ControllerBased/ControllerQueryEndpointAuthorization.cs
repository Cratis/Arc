// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Cratis.Arc.Queries.ControllerBased;

/// <summary>
/// Identifies authorization added to the mapped MVC endpoints rather than the action Arc invokes.
/// </summary>
static class ControllerQueryEndpointAuthorization
{
    /// <summary>
    /// Checks whether any mapped route for the action has authorization metadata this query cannot apply.
    /// </summary>
    /// <param name="action">The controller action to be invoked.</param>
    /// <param name="endpoints">The completed MVC endpoint catalog.</param>
    /// <param name="hasFallbackPolicy">Whether an authorization fallback policy the transport does not apply itself covers endpoints without authorization data that do not allow anonymous access.</param>
    /// <returns>Whether to require invocation through MVC.</returns>
    internal static bool RequiresMvcAuthorization(ControllerActionDescriptor action, EndpointDataSource? endpoints, bool hasFallbackPolicy) =>
        endpoints?.Endpoints.Any(endpoint => IsRouteFor(endpoint, action) && (HasEndpointAuthorization(endpoint, action) || IsCoveredByFallbackPolicy(endpoint, hasFallbackPolicy))) ?? true;

    static bool IsRouteFor(Endpoint endpoint, ControllerActionDescriptor action) =>
        endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } mapped &&
        mapped.ControllerTypeInfo == action.ControllerTypeInfo && mapped.MethodInfo == action.MethodInfo;

    static bool IsCoveredByFallbackPolicy(Endpoint endpoint, bool hasFallbackPolicy) =>
        hasFallbackPolicy &&
        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null &&
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count == 0;

    static bool HasEndpointAuthorization(Endpoint endpoint, ControllerActionDescriptor action) =>
        endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is not null ||
        endpoint.Metadata.GetMetadata<IAuthorizationRequirementData>() is not null ||
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => !IsReflectedAuthorization(data, action));

    static bool IsReflectedAuthorization(IAuthorizeData data, ControllerActionDescriptor action) =>
        data.GetType() == typeof(AuthorizeAttribute) &&
        action.EndpointMetadata.Contains(data, ReferenceEqualityComparer.Instance) &&
        action.MethodInfo.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Concat(action.ControllerTypeInfo.GetCustomAttributes<AuthorizeAttribute>(inherit: true))
            .Any(attribute => attribute.Policy == data.Policy && attribute.Roles == data.Roles && attribute.AuthenticationSchemes == data.AuthenticationSchemes);
}
