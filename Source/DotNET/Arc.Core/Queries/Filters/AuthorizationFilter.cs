// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.Filters;

/// <summary>
/// Represents a query filter that authorizes queries before they are performed.
/// </summary>
/// <param name="queryPerformerProviders">The <see cref="IQueryPerformerProviders"/> to use for finding query performers.</param>
public class AuthorizationFilter(IQueryPerformerProviders queryPerformerProviders) : IAuthorizationQueryFilter
{
    /// <inheritdoc/>
    public async Task<QueryResult> OnPerform(QueryContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        if (!queryPerformerProviders.TryGetPerformersFor(context.Name, out var performer))
        {
            return QueryResult.Success(context.CorrelationId);
        }

        if (performer is IMvcAuthorizedQueryTarget mvc && (context.ServiceProvider is not { } mvcServices || mvc.RequiresMvcAuthorization(mvcServices, transportAppliesFallback: true)))
        {
            // The query pipeline never runs MVC filters or endpoint authorization, so it must not stand in for them.
            return QueryResult.Unauthorized(context.CorrelationId);
        }

        if (context.ServiceProvider is null)
        {
            var typeRequiresScope = performer.Type is { } type && AuthorizationAttributeGuard.RequiresScopedEvaluation(type);
            var methodRequiresScope = performer is IAuthorizationQueryTarget declared &&
                AuthorizationAttributeGuard.RequiresScopedEvaluation(declared.AuthorizationMethod);
            var opaqueMethodRequiresScope = performer is not IAuthorizationQueryTarget &&
                performer.Type is { } opaqueType && AuthorizationAttributeGuard.HasAdvancedMethod(opaqueType);
            if (typeRequiresScope || methodRequiresScope || opaqueMethodRequiresScope)
            {
                return QueryResult.Unauthorized(context.CorrelationId);
            }
        }

        bool allowed;
        try
        {
            if (context.ServiceProvider is { } services)
            {
                allowed = await AuthorizeWithScope(performer, context, services);
            }
            else
            {
                allowed = performer.IsAuthorized(context);
            }
        }
        catch (AsynchronousAuthorizationRequired)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            return QueryResult.Unauthorized(context.CorrelationId);
        }

        context.CancellationToken.ThrowIfCancellationRequested();
        return allowed ? QueryResult.Success(context.CorrelationId) : QueryResult.Unauthorized(context.CorrelationId);
    }

    static async Task<bool> AuthorizeWithScope(IQueryPerformer performer, QueryContext context, IServiceProvider services)
    {
        var declarations = services.GetService<AuthorizationDeclarations>() ??
            throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.");
        var evaluation = services.GetService<AuthorizationEvaluation>() ??
            throw new InvalidAuthorizationConfiguration("Authorization evaluation is unavailable.");
        var target = QueryAuthorizationTarget.For(performer, declarations);
        if (performer is ModelBoundQueryPerformer { RequiresCallerIdentity: true } modelBound &&
            !await HasCallerIdentity(modelBound, evaluation, context, services))
        {
            return false;
        }

        Func<bool>? legacyVerdict = performer is IFrameworkAuthorizationQueryTarget { HasIndependentLegacyVerdict: false }
            ? null
            : () => performer.IsAuthorized(context);
        return await evaluation.IsAuthorized(target, context, services, context.CancellationToken, legacyVerdict);
    }

    static async Task<bool> HasCallerIdentity(ModelBoundQueryPerformer performer, AuthorizationEvaluation evaluation, QueryContext context, IServiceProvider services)
    {
        var prepared = context.PreparedAuthorization ??= await evaluation.Prepare(performer.AuthorizationMethod, services, context.CancellationToken);
        return performer.HasCallerIdentity(prepared.SelectedPrincipal);
    }
}