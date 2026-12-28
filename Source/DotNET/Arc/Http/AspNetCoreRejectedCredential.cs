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

        if (ApplicationStoredFailure(context))
        {
            return true;
        }

        var schemes = await SelectSchemes(context.RequestServices, target, policy, policyProvider);
        return await Evaluate(context, schemes.All, schemes.Identity, cancellationToken);
    }

    /// <summary>Checks only the schemes selected by an MVC authorization policy.</summary>
    /// <param name="context">The ASP.NET Core request context.</param>
    /// <param name="policy">The action's effective authorization policy.</param>
    /// <returns>Whether a selected scheme rejected a presented credential.</returns>
    internal static async Task<bool> IsPresentForPolicy(HttpContext context, AuthorizationPolicy policy)
    {
        if (policy.AuthenticationSchemes.Count > 0)
        {
            return await Evaluate(context, policy.AuthenticationSchemes, policy.AuthenticationSchemes, context.RequestAborted);
        }

        if (!CapabilityProductSchemes.HasVerifiedRawPat(context) && ApplicationStoredFailure(context))
        {
            return true;
        }

        var provider = context.RequestServices.GetService<IAuthenticationSchemeProvider>();
        var scheme = provider is null ? null : await provider.GetDefaultAuthenticateSchemeAsync();
        return scheme is not null && await Evaluate(context, [scheme.Name], [scheme.Name], context.RequestAborted);
    }

    /// <summary>Checks for a failure stored by the application, because ASP.NET Core stores only successful results.</summary>
    /// <param name="context">The ASP.NET Core request context.</param>
    /// <returns>Whether a failure is stored. It is unknown which credential was judged, so it is never excused.</returns>
    static bool ApplicationStoredFailure(HttpContext context) =>
        context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Failure is not null;

    static async Task<bool> Evaluate(HttpContext context, IEnumerable<string> schemes, IReadOnlyCollection<string> identitySchemes, CancellationToken cancellationToken)
    {
        var authentication = context.RequestServices.GetService<IAuthenticationService>();
        if (authentication is null)
        {
            return false;
        }

        if (CapabilityProductSchemes.HasVerifiedRawPat(context))
        {
            return await RejectsBesidePat(context, authentication, schemes, cancellationToken);
        }

        // ASP.NET Core combines the principals of successful schemes and discards failures.
        // Check the individual outcomes without replacing User.
        var accepted = new List<AcceptedScheme>();
        var rejected = new List<RejectingScheme>();
        var threw = false;
        foreach (var scheme in schemes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await Ask(context, authentication, scheme);
            if (result is { Succeeded: true, Ticket: { } ticket })
            {
                // A scheme that does not supply the operation's identity cannot excuse one that does.
                if (identitySchemes.Contains(scheme) && ticket.Principal.Identities.Any(identity => identity.IsAuthenticated))
                {
                    accepted.Add(new(scheme, ticket));
                }
            }
            else if (result is null || result.Failure is not null)
            {
                rejected.Add(new(scheme, result?.Failure?.GetType()));
                threw |= result is null;
            }
        }

        if (rejected.Count == 0)
        {
            return false;
        }

        if (threw || accepted.Count == 0 || AuthenticationRetry.PresentationOn(context) is not { } presentation)
        {
            return true;
        }

        return await RejectsBesideBearer(context, accepted, rejected, presentation, cancellationToken);
    }

    static async Task<AuthenticateResult?> Ask(HttpContext context, IAuthenticationService authentication, string scheme)
    {
        try
        {
            return await authentication.AuthenticateAsync(context, scheme);
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return null;
        }
    }

    static async Task<bool> RejectsBesidePat(HttpContext context, IAuthenticationService authentication, IEnumerable<string> schemes, CancellationToken cancellationToken)
    {
        foreach (var scheme in schemes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await Ask(context, authentication, scheme) is not { Failure: null } &&
                await CapabilityProductSchemes.RejectsAnotherCredential(context, scheme))
            {
                return true;
            }
        }

        return false;
    }

    static async Task<bool> RejectsBesideBearer(
        HttpContext context,
        List<AcceptedScheme> accepted,
        List<RejectingScheme> rejected,
        BearerPresentation presentation,
        CancellationToken cancellationToken)
    {
        // Each scheme is asked twice in isolation, so that the bearer is all that differs between the answers.
        // The first answer must repeat the live one. Otherwise the scheme depends on something the isolated request lacks.
        var acceptedBearer = false;
        foreach (var scheme in accepted)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await AuthenticationRetry.Ask(context, scheme.Name, removed: null) is not { Succeeded: true, Ticket: { } repeated } ||
                !IsSameCaller(repeated, scheme.Ticket))
            {
                return true;
            }

            var retry = await AuthenticationRetry.Ask(context, scheme.Name, presentation);
            if (retry is not { Failure: null })
            {
                // The scheme judged something other than the bearer, for example a header that is valid only once.
                return true;
            }

            acceptedBearer |= !retry.Succeeded || retry.Ticket?.AuthenticationScheme != scheme.Ticket.AuthenticationScheme;
        }

        if (!acceptedBearer)
        {
            return true;
        }

        foreach (var scheme in rejected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var repeated = await AuthenticationRetry.Ask(context, scheme.Name, removed: null);
            if (repeated?.Failure is null || repeated.Failure.GetType() != scheme.Failure ||
                await AuthenticationRetry.Ask(context, scheme.Name, presentation) is not { Failure: null })
            {
                return true;
            }
        }

        return false;
    }

    static bool IsSameCaller(AuthenticationTicket repeated, AuthenticationTicket live) =>
        repeated.AuthenticationScheme == live.AuthenticationScheme &&
        AuthenticatedClaims(repeated).SetEquals(AuthenticatedClaims(live));

    static HashSet<(string? AuthenticationType, string Type, string Value)> AuthenticatedClaims(AuthenticationTicket ticket) =>
        [.. ticket.Principal.Identities.Where(identity => identity.IsAuthenticated)
            .SelectMany(identity => identity.Claims.Select(claim => (identity.AuthenticationType, claim.Type, claim.Value)))];

    static async Task<SelectedSchemes> SelectSchemes(
        IServiceProvider services,
        MemberInfo? target,
        AuthorizationPolicy? policy,
        IAuthorizationPolicyProvider? policyProvider)
    {
        // The operation's own schemes supply its identity, then the endpoint policy's, then the default.
        var schemeProvider = services.GetService<IAuthenticationSchemeProvider>();
        var defaultScheme = schemeProvider is null ? null : await schemeProvider.GetDefaultAuthenticateSchemeAsync();
        HashSet<string> identity = defaultScheme is null ? [] : [defaultScheme.Name];
        var all = new HashSet<string>(identity, StringComparer.Ordinal);
        if (policy?.AuthenticationSchemes.Count > 0)
        {
            identity = [.. policy.AuthenticationSchemes];
            all.UnionWith(identity);
        }

        var operation = new HashSet<string>(StringComparer.Ordinal);
        if (target is not null)
        {
            await AddArcSchemes(services, target, operation, policyProvider);
        }

        all.UnionWith(operation);
        return new(all, operation.Count > 0 ? operation : identity);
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

    readonly record struct SelectedSchemes(HashSet<string> All, HashSet<string> Identity);

    readonly record struct AcceptedScheme(string Name, AuthenticationTicket Ticket);

    readonly record struct RejectingScheme(string Name, Type? Failure);
}
