// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Types;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authentication;

/// <summary>
/// Represents the authentication service.
/// </summary>
/// <param name="handlers">The authentication handlers.</param>
public class Authentication(IInstancesOf<IAuthenticationHandler> handlers) : IAuthentication
{
    readonly IEnumerable<ITransformClaims> _transformations = [];
    readonly IEnumerable<IProvideRoles> _rolesProviders = [];
    readonly ILogger? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="Authentication"/> class that also applies claims transformations and roles providers.
    /// </summary>
    /// <param name="handlers">The authentication handlers.</param>
    /// <param name="transformations">The claims transformations, run in order on the principal a handler authenticated.</param>
    /// <param name="rolesProviders">The roles providers, run after the transformations.</param>
    /// <param name="logger">The logger, told why a step refused the request.</param>
    public Authentication(
        IInstancesOf<IAuthenticationHandler> handlers,
        IInstancesOf<ITransformClaims> transformations,
        IInstancesOf<IProvideRoles> rolesProviders,
        ILogger<Authentication>? logger = default)
        : this(handlers)
    {
        _transformations = transformations;
        _rolesProviders = rolesProviders;
        _logger = logger;
    }

    /// <inheritdoc/>
    public bool HasHandlers => handlers.Any();

    /// <inheritdoc/>
    public async Task<AuthenticationResult> HandleAuthentication(IHttpRequestContext context)
    {
        var metadata = context.GetEndpointMetadata();
        var checkRemaining = metadata is { RefusesRejectedCredentials: true } or { CheckCredentialsAtSubscription: true };
        if (metadata is { AllowAnonymous: true, CheckCredentialsAtSubscription: true })
        {
            RejectedCredential.DeferCheck(context, () => CheckNonAnonymousHandlers(context));
        }

        using var applicable = handlers.Where(handler => metadata?.AllowAnonymous != true || handler.AppliesToAnonymousEndpoints).GetEnumerator();
        while (applicable.MoveNext())
        {
            var result = checkRemaining
                ? await AuthenticateForAdmission(applicable.Current, context)
                : await applicable.Current.HandleAuthentication(context);
            if (result.IsAuthenticated)
            {
                if (checkRemaining && result.Failure is null)
                {
                    await CheckRemainingCredentials(applicable, context);
                }

                return await Enrich(result, context);
            }

            if (result.Failure is not null)
            {
                return result;
            }
        }

        return AuthenticationResult.Anonymous;
    }

    static async Task CheckRemainingCredentials(IEnumerator<IAuthenticationHandler> handlers, IHttpRequestContext context)
    {
        while (handlers.MoveNext())
        {
            if ((await AuthenticateForAdmission(handlers.Current, context)).Failure is not null)
            {
                // Preserve the selected identity for ordinary anonymous subscriptions on the shared transport.
                RejectedCredential.Mark(context);
                return;
            }
        }
    }

    static async Task<AuthenticationResult> AuthenticateForAdmission(IAuthenticationHandler handler, IHttpRequestContext context)
    {
        try
        {
            return await handler.HandleAuthentication(context);
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return AuthenticationResult.Failed("Authentication did not complete");
        }
    }

    async Task<bool> CheckNonAnonymousHandlers(IHttpRequestContext context)
    {
        foreach (var handler in handlers.Where(handler => !handler.AppliesToAnonymousEndpoints))
        {
            context.RequestAborted.ThrowIfCancellationRequested();
            if ((await AuthenticateForAdmission(handler, context)).Failure is not null)
            {
                return true;
            }
        }

        return false;
    }

    async Task<AuthenticationResult> Enrich(AuthenticationResult result, IHttpRequestContext context)
    {
        var transformations = _transformations.ToArray();
        var rolesProviders = _rolesProviders.ToArray();
        if (transformations.Length == 0 && rolesProviders.Length == 0)
        {
            return result;
        }

        var enriched = await PrincipalEnrichment.Apply(result.Principal!, context, transformations, rolesProviders);
        return enriched.Failure is not null ? Refused(enriched.Failure) : AuthenticationResult.Succeeded(enriched.Principal!);
    }

    AuthenticationResult Refused(AuthenticationFailure failure)
    {
        _logger?.PrincipalNotCompleted(failure.Reason.Value);
        return AuthenticationResult.Failed(failure.Reason);
    }
}
