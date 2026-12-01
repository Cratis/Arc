// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries;

/// <summary>
/// Identifies performers whose authorization partly lives in the MVC pipeline, which a dispatch through the query pipeline does not run.
/// </summary>
internal interface IMvcAuthorizedQueryTarget
{
    /// <summary>
    /// Checks whether running the query outside MVC could bypass filter, endpoint or fallback authorization.
    /// </summary>
    /// <param name="services">The services for the executing request.</param>
    /// <param name="transportAppliesFallback">Whether the calling transport already applies the authorization fallback policy itself.</param>
    /// <returns>Whether MVC must execute the query.</returns>
    bool RequiresMvcAuthorization(IServiceProvider services, bool transportAppliesFallback);
}
