// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries;

/// <summary>
/// Shares the direct endpoint's anonymous access contract with query hub admission.
/// </summary>
internal static class QueryEndpointAccess
{
    /// <summary>
    /// Determines whether host fallback authorization is deferred to the query pipeline.
    /// </summary>
    /// <param name="performer">The query performer.</param>
    /// <param name="services">The host services used to resolve guest policy declarations.</param>
    /// <returns>Whether the query allows anonymous endpoint access.</returns>
    internal static bool AllowsAnonymous(IQueryPerformer performer, IServiceProvider services) =>
        performer.AllowsAnonymousAccess || GuestPolicyEndpointAccess.ForQuery(performer, services) || QueryHealthEndpointAccess.ForQuery(performer, services);

    /// <summary>Finds the operation to check for rejected credentials when identity affects admission.</summary>
    /// <param name="performer">The query performer.</param>
    /// <param name="services">The services that resolve the query's authorization declaration.</param>
    /// <returns>The operation to check, or null for an ordinary anonymous query.</returns>
    internal static MemberInfo? CredentialTarget(IQueryPerformer performer, IServiceProvider services)
    {
        if (performer is ModelBoundQueryPerformer { RequiresCallerIdentity: true } modelBound)
        {
            return modelBound.AuthorizationMethod;
        }

        using var scope = services.CreateScope();
        return ScopedCredentialTarget(performer, scope.ServiceProvider);
    }

    /// <summary>Finds the operation to check for rejected credentials, using services that are already scoped.</summary>
    /// <param name="performer">The query performer.</param>
    /// <param name="scopedServices">Scoped services that resolve the query's authorization declaration.</param>
    /// <returns>The operation to check, or null for an ordinary anonymous query.</returns>
    internal static MemberInfo? ScopedCredentialTarget(IQueryPerformer performer, IServiceProvider scopedServices)
    {
        if (performer is ModelBoundQueryPerformer { RequiresCallerIdentity: true } modelBound)
        {
            return modelBound.AuthorizationMethod;
        }

        var declarations = scopedServices.GetService<AuthorizationDeclarations>();
        if (declarations is null)
        {
            return null;
        }

        var declaration = QueryAuthorizationTarget.Describe(performer, declarations);
        return declaration is { Requirements.Count: > 0 } or { RequiredScopes.Count: > 0 }
            ? QueryAuthorizationTarget.For(performer, declarations)
            : null;
    }
}
