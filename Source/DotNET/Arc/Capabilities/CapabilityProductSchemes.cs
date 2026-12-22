// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Net.Http.Headers;

namespace Cratis.Arc.Capabilities;

/// <summary>Separates the verified PAT of a capability request from the credentials the product's own schemes read.</summary>
internal static class CapabilityProductSchemes
{
    static readonly object _verifiedRawPatKey = new();

    /// <summary>Identifies a PAT presentation distinct from JWT syntax.</summary>
    /// <param name="presentation">The credential presentation.</param>
    /// <returns>Whether the presented bearer is in the PAT namespace and cannot be a compact JWT.</returns>
    internal static bool IsRawPat(CredentialPresentation presentation) =>
        presentation is { Refusal: null, Shape: PresentedCredentialShape.PatBearer } &&
        presentation.Authorization.Count == 1 && !presentation.Authorization[0].Contains('.');

    /// <summary>Records the capability caller's verified raw PAT for later endpoint admission checks.</summary>
    /// <param name="context">The capability request.</param>
    internal static void MarkVerifiedRawPat(HttpContext context) => context.Items[_verifiedRawPatKey] = true;

    /// <summary>Checks whether the capability gate verified the only bearer on the request as a raw PAT.</summary>
    /// <param name="context">The capability request.</param>
    /// <returns>Whether the bearer is a verified raw PAT.</returns>
    internal static bool HasVerifiedRawPat(HttpContext context) => context.Items.ContainsKey(_verifiedRawPatKey);

    /// <summary>Checks whether a scheme that rejected the request did so for another credential than the verified raw PAT.</summary>
    /// <param name="context">The request the scheme rejected.</param>
    /// <param name="scheme">The configured scheme name.</param>
    /// <returns>True unless the bearer is a verified raw PAT and the scheme rejects nothing else on the request.</returns>
    /// <remarks>
    /// Arc verified the PAT, so a scheme for another kind of credential has no say in it. Asking the scheme again without
    /// the PAT works for every handler, its events and the schemes it forwards to, and still finds a rejected credential elsewhere.
    /// </remarks>
    internal static async Task<bool> RejectsAnotherCredential(HttpContext context, string scheme)
    {
        if (!HasVerifiedRawPat(context))
        {
            return true;
        }

        // Handlers keep their result for the service scope, so only a new scope evaluates the scheme again. It lives until the
        // response completes, because a handler may have registered response callbacks.
        var scope = context.RequestServices.CreateAsyncScope();
        context.Response.RegisterForDisposeAsync(scope);
        var services = context.RequestServices;
        var authorization = context.Request.Headers.Authorization;
        try
        {
            context.RequestServices = scope.ServiceProvider;
            context.Request.Headers.Remove(HeaderNames.Authorization);
            return (await scope.ServiceProvider.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme)).Failure is not null;
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return true;
        }
        finally
        {
            context.Request.Headers.Authorization = authorization;
            context.RequestServices = services;
        }
    }
}
