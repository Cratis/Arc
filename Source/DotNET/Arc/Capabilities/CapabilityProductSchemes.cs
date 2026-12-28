// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.AspNetCore.Http;
using Cratis.Arc.Http;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Authentication;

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
    /// The second ask can identify a rejection unrelated to the PAT. A handler caching its rejection in a forwarded
    /// feature or reading the original request through <see cref="IHttpContextAccessor"/> can still repeat the rejection.
    /// </remarks>
    internal static async Task<bool> RejectsAnotherCredential(HttpContext context, string scheme)
    {
        if (!HasVerifiedRawPat(context) || AuthenticationRetry.IsRetry(context))
        {
            return true;
        }

        try
        {
            // The new scope gets a fresh handler. Its response callbacks are discarded with the isolated response.
            await using var scope = context.RequestServices.CreateAsyncScope();
            var retry = AuthenticationRetry.WithoutAuthorization(context, scope.ServiceProvider);
            return (await retry.AuthenticateAsync(scheme)).Failure is not null;
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return true;
        }
    }
}
