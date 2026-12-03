// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Cratis.Arc.Queries.ControllerBased;

/// <summary>
/// Identifies MVC authorization that is not enforced by Arc's query pipeline.
/// </summary>
static class ControllerQueryAuthorizationFilters
{
    /// <summary>
    /// Public filter factories that shape the MVC request and never decide who may call the action.
    /// Any other filter factory is unknown and is refused, so authorization cannot be skipped silently.
    /// </summary>
    static readonly Type[] _harmlessFactories =
    [
        typeof(ResponseCacheAttribute),
        typeof(RequestSizeLimitAttribute),
        typeof(DisableRequestSizeLimitAttribute),
        typeof(RequestFormLimitsAttribute),
        typeof(AutoValidateAntiforgeryTokenAttribute),
        typeof(ValidateAntiForgeryTokenAttribute),
        typeof(IgnoreAntiforgeryTokenAttribute)
    ];

    /// <summary>
    /// Checks whether invoking the action outside MVC could skip authorization.
    /// </summary>
    /// <param name="descriptor">The MVC filter descriptor.</param>
    /// <returns>Whether the filter must be run by MVC.</returns>
    internal static bool RequiresMvcAuthorization(FilterDescriptor descriptor)
    {
        var filter = descriptor.Filter;
        if (filter is ScopeCeilingFilter)
        {
            // Arc enforces the same scope ceiling when it authorizes the query.
            return false;
        }

        if (filter is IAuthorizationFilter or IAsyncAuthorizationFilter)
        {
            return true;
        }

        var type = filter.GetType();
        if (type == typeof(TypeFilterAttribute))
        {
            var implementation = ((TypeFilterAttribute)filter).ImplementationType;
            return implementation != typeof(ScopeCeilingFilter) && MayAuthorize(implementation);
        }

        if (filter is ServiceFilterAttribute serviceFilter)
        {
            return MayAuthorize(serviceFilter.ServiceType);
        }

        // MiddlewareFilterAttribute can run arbitrary middleware, so it remains MVC-only.
        return filter is IFilterFactory && !IsKnownHarmlessFactory(type);
    }

    static bool MayAuthorize(Type implementation) =>
        typeof(IAuthorizationFilter).IsAssignableFrom(implementation) ||
        typeof(IAsyncAuthorizationFilter).IsAssignableFrom(implementation) ||
        typeof(IFilterFactory).IsAssignableFrom(implementation);

    static bool IsKnownHarmlessFactory(Type type) =>
        type == typeof(SaveTempDataAttribute) ||
        type == typeof(FormatFilterAttribute) ||
        IsKnownMvcResultFactory(type) ||
        _harmlessFactories.Any(harmless => harmless.IsAssignableFrom(type));

    /// <summary>
    /// Checks for internal API controller factories that only handle model-state and client-error results.
    /// </summary>
    /// <param name="type">The filter factory type.</param>
    /// <returns>Whether the factory is known to handle only results.</returns>
    static bool IsKnownMvcResultFactory(Type type) =>
        type.Assembly == typeof(ApiControllerAttribute).Assembly &&
        (string.Equals(type.Name, "ModelStateInvalidFilterFactory", StringComparison.Ordinal) ||
            string.Equals(type.Name, "ClientErrorResultFilterFactory", StringComparison.Ordinal));
}
