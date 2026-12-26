// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Cratis.Arc.Authorization;

/// <summary>Checks for a rejected credential before admitting an MVC action authorized by another scheme.</summary>
/// <param name="policyProvider">Resolves the policies named by the action and its filters.</param>
internal sealed class RejectedCredentialFilter(IAuthorizationPolicyProvider policyProvider) : IAsyncResourceFilter
{
    /// <inheritdoc/>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var endpoint = context.HttpContext.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is null && !context.Filters.OfType<IAllowAnonymousFilter>().Any())
        {
            var policy = await EffectivePolicy(context.Filters, endpoint);
            if (policy is not null && await AspNetCoreRejectedCredential.IsPresentForPolicy(context.HttpContext, policy))
            {
                context.Result = new UnauthorizedResult();
                return;
            }
        }

        await next();
    }

    async Task<AuthorizationPolicy?> EffectivePolicy(IEnumerable<IFilterMetadata> filters, Endpoint? endpoint)
    {
        var policies = new List<AuthorizationPolicy>();
        foreach (var filter in filters.OfType<AuthorizeFilter>())
        {
            var policy = filter.Policy ?? await AuthorizationPolicy.CombineAsync(filter.PolicyProvider ?? policyProvider, filter.AuthorizeData ?? []);
            if (policy is not null)
            {
                policies.Add(policy);
            }
        }

        if (endpoint is null)
        {
            return policies.Count == 0 ? null : AuthorizationPolicy.Combine(policies);
        }

        var endpointPolicy = await AuthorizationPolicy.CombineAsync(
            policyProvider,
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>());
        if (endpointPolicy is not null)
        {
            policies.Add(endpointPolicy);
        }

        var requirements = endpoint.Metadata.GetOrderedMetadata<IAuthorizationRequirementData>().SelectMany(data => data.GetRequirements()).ToArray();
        if (requirements.Length > 0)
        {
            policies.Add(new AuthorizationPolicy(requirements, []));
        }

        return policies.Count == 0 ? null : AuthorizationPolicy.Combine(policies);
    }
}
