// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Cratis.Arc.Queries.ControllerBased;

/// <summary>
/// Identifies MVC authorization that is not enforced by Arc's query pipeline.
/// </summary>
static class ControllerQueryAuthorizationFilters
{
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

        return filter is IFilterFactory && !IsKnownMvcResultFactory(type);
    }

    static bool MayAuthorize(Type implementation) =>
        typeof(IAuthorizationFilter).IsAssignableFrom(implementation) ||
        typeof(IAsyncAuthorizationFilter).IsAssignableFrom(implementation) ||
        typeof(IFilterFactory).IsAssignableFrom(implementation);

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
