// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Cratis.Arc.Capabilities;
using Cratis.Arc.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>Checks individual ASP.NET Core schemes for failures even if a different scheme succeeded.</summary>
internal static class AspNetCoreRejectedCredential
{
    /// <summary>Checks for authentication failures applicable to the operation without replacing the principal.</summary>
    /// <param name="context">The ASP.NET Core request context.</param>
    /// <param name="target">The operation under admission.</param>
    /// <param name="hostPolicyOnly">Whether only a host policy requires authorization.</param>
    /// <param name="cancellationToken">The cancellation token for the check.</param>
    /// <returns>Whether an applicable scheme rejected a presented credential.</returns>
    internal static async Task<bool> IsPresent(HttpContext context, MemberInfo? target, bool hostPolicyOnly, CancellationToken cancellationToken)
    {
        var policyProvider = context.RequestServices.GetService<IAuthorizationPolicyProvider>();
        var policy = await EndpointPolicy(context.GetEndpoint(), policyProvider);
        if (hostPolicyOnly && policy is null)
        {
            return false;
        }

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
        foreach (var scheme in await SelectSchemes(context.RequestServices, target, policy, policyProvider))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await SchemeRejectedCredential(context, authentication, scheme))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Checks only the schemes selected by an MVC authorization policy.</summary>
    /// <param name="context">The ASP.NET Core request context.</param>
    /// <param name="policy">The action's effective authorization policy.</param>
    /// <returns>Whether a selected scheme rejected a presented credential.</returns>
    internal static async Task<bool> IsPresentForPolicy(HttpContext context, AuthorizationPolicy policy)
    {
        var authentication = context.RequestServices.GetService<IAuthenticationService>();
        if (authentication is null)
        {
            return false;
        }

        if (policy.AuthenticationSchemes.Count == 0)
        {
            context.RequestAborted.ThrowIfCancellationRequested();
            if (!CapabilityProductSchemes.HasVerifiedRawPat(context) &&
                context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Failure is not null)
            {
                return true;
            }

            var provider = context.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
            var scheme = await provider.GetDefaultAuthenticateSchemeAsync();
            return scheme is not null && await SchemeRejectedCredential(context, authentication, scheme.Name);
        }

        foreach (var scheme in policy.AuthenticationSchemes)
        {
            context.RequestAborted.ThrowIfCancellationRequested();
            if (await SchemeRejectedCredential(context, authentication, scheme))
            {
                return true;
            }
        }

        return false;
    }

    static async Task<bool> SchemeRejectedCredential(HttpContext context, IAuthenticationService authentication, string scheme)
    {
        try
        {
            if ((await authentication.AuthenticateAsync(context, scheme)).Failure is null)
            {
                return false;
            }
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            // A scheme that throws rejected the request, unless only the verified PAT made it do so.
        }

        return await CapabilityProductSchemes.RejectsAnotherCredential(context, scheme);
    }

    static async Task<HashSet<string>> SelectSchemes(
        IServiceProvider services,
        MemberInfo? target,
        AuthorizationPolicy? policy,
        IAuthorizationPolicyProvider? policyProvider)
    {
        var schemes = new HashSet<string>(StringComparer.Ordinal);
        var schemeProvider = services.GetService<IAuthenticationSchemeProvider>();
        if (schemeProvider is not null && await schemeProvider.GetDefaultAuthenticateSchemeAsync() is { } defaultScheme)
        {
            schemes.Add(defaultScheme.Name);
        }

        if (policy is not null)
        {
            schemes.UnionWith(policy.AuthenticationSchemes);
        }

        if (target is not null)
        {
            await AddArcSchemes(services, target, schemes, policyProvider);
        }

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
