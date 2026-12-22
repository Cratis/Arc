// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.AspNetCore.Http;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Cratis.Arc.Capabilities;

/// <summary>Identifies product schemes whose credential source is unambiguous.</summary>
internal static class CapabilityProductSchemes
{
    static readonly JwtBearerEvents _defaultEvents = new();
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

    /// <summary>Checks whether the scheme cannot authenticate the presented credential.</summary>
    /// <param name="context">The request with the verified capability credential.</param>
    /// <param name="scheme">The configured scheme name.</param>
    /// <returns>Whether the only presented credential is a verified raw PAT and the scheme only reads standard JWTs.</returns>
    internal static async Task<bool> DoesNotApply(HttpContext context, string scheme)
    {
        if (!context.Items.ContainsKey(_verifiedRawPatKey))
        {
            return false;
        }

        var services = context.RequestServices;
        var provider = services.GetRequiredService<IAuthenticationSchemeProvider>();
        if ((await provider.GetSchemeAsync(scheme))?.HandlerType != typeof(JwtBearerHandler))
        {
            return false;
        }

        var options = services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(scheme);
        return options.ForwardAuthenticate is null && options.ForwardDefault is null && options.ForwardDefaultSelector is null &&
            !options.UseSecurityTokenValidators && options.TokenHandlers.Count == 1 && options.TokenHandlers[0].GetType() == typeof(JsonWebTokenHandler) &&
            options.TokenValidationParameters.TokenReader is null && UsesBuiltInCredentialEvents(options) &&
            IsRawPat(services.GetRequiredService<CredentialPresentationGate>().Inspect(new AspNetCoreHttpRequestContext(context)));
    }

    static bool UsesBuiltInCredentialEvents(JwtBearerOptions options) =>
        options.EventsType is null && (options.Events is null ||
            (options.Events.GetType() == typeof(JwtBearerEvents) &&
                options.Events.OnMessageReceived == _defaultEvents.OnMessageReceived &&
                options.Events.OnAuthenticationFailed == _defaultEvents.OnAuthenticationFailed));
}
