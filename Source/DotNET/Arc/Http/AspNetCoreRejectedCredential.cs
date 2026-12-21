// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>Checks individual ASP.NET Core schemes for failures even if a different scheme succeeded.</summary>
internal static class AspNetCoreRejectedCredential
{
    /// <summary>Checks for authentication failures applicable to the operation without replacing the principal.</summary>
    /// <param name="context">The ASP.NET Core request context.</param>
    /// <param name="target">The operation under admission.</param>
    /// <param name="cancellationToken">The cancellation token for the check.</param>
    /// <returns>Whether an applicable scheme rejected a presented credential.</returns>
    internal static async Task<bool> IsPresent(HttpContext context, MemberInfo target, CancellationToken cancellationToken)
    {
        if (context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Failure is not null)
        {
            return true;
        }

        var authentication = context.RequestServices.GetService<IAuthenticationService>();
        if (authentication is null)
        {
            return false;
        }

        // PolicyEvaluator aggregates successes and discards failures. Check the individual schemes without replacing User.
        foreach (var scheme in await SelectSchemes(context, target))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await authentication.AuthenticateAsync(context, scheme);
            if (result.Failure is not null)
            {
                return true;
            }
        }

        return false;
    }

    static async Task<HashSet<string>> SelectSchemes(HttpContext context, MemberInfo target)
    {
        var services = context.RequestServices;
        var schemes = new HashSet<string>(StringComparer.Ordinal);
        var schemeProvider = services.GetService<IAuthenticationSchemeProvider>();
        if (schemeProvider is not null && await schemeProvider.GetDefaultAuthenticateSchemeAsync() is { } defaultScheme)
        {
            schemes.Add(defaultScheme.Name);
        }

        var policyProvider = services.GetService<IAuthorizationPolicyProvider>();
        var policy = await EndpointPolicy(context.GetEndpoint(), policyProvider);
        if (policy is not null)
        {
            schemes.UnionWith(policy.AuthenticationSchemes);
        }

        await AddArcSchemes(services, target, schemes, policyProvider);
        return schemes;
    }

    static Task<AuthorizationPolicy?> EndpointPolicy(Endpoint? endpoint, IAuthorizationPolicyProvider? provider) =>
        provider is null
            ? Task.FromResult<AuthorizationPolicy?>(null)
            : AuthorizationPolicy.CombineAsync(
                provider,
                endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>() ?? [],
                endpoint?.Metadata.GetOrderedMetadata<AuthorizationPolicy>() ?? []);

    static async Task AddArcSchemes(IServiceProvider services, MemberInfo target, HashSet<string> schemes, IAuthorizationPolicyProvider? policyProvider)
    {
        if (services.GetService<AuthorizationDeclarations>() is not { } declarations)
        {
            return;
        }

        var declaration = target is MethodInfo method ? declarations.For(method) : declarations.For((Type)target);
        foreach (var requirement in declaration.Requirements)
        {
            schemes.UnionWith(requirement.AuthenticationSchemes);
            var policy = await NamedPolicy(requirement.Policy, policyProvider);
            if (policy is not null)
            {
                schemes.UnionWith(policy.AuthenticationSchemes);
            }
        }
    }

    static Task<AuthorizationPolicy?> NamedPolicy(string? name, IAuthorizationPolicyProvider? provider) =>
        provider is null || string.IsNullOrEmpty(name) ? Task.FromResult<AuthorizationPolicy?>(null) : provider.GetPolicyAsync(name);
}
