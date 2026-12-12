// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Auditing;
using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Admits a request into its rehearsal context, or refuses it with 403 when it asks for a rehearsal it may not run in.
/// </summary>
/// <remarks>
/// Hosts call this once per request after authentication, before the request is handled. HTTP requests, WebSocket upgrades and
/// server-sent event streams are all admitted the same way.
/// </remarks>
public static class RehearsalAdmission
{
    /// <summary>
    /// Resolves the rehearsal context of a request and refuses the request if it is not allowed.
    /// </summary>
    /// <param name="request">The authenticated request.</param>
    /// <returns><see langword="true"/> if the request may continue; <see langword="false"/> when it was refused with 403.</returns>
    public static async Task<bool> Admit(IHttpRequestContext request)
    {
        var resolution = await RehearsalResolutions.For(request);
        var logger = request.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger(typeof(RehearsalAdmission).FullName!) ?? NullLogger.Instance;
        if (resolution.OverridesDropped)
        {
            logger.AvailabilityOverridesDropped(request.Path);
        }

        if (resolution.Refusal is not { } refusal)
        {
            await RequestAudit.Admitted(request, resolution.Context!);
            return true;
        }

        logger.RehearsalRefused(resolution.RequestedRehearsal, refusal, request.Path);
        request.SetStatusCode(HttpStatusCode.Forbidden);
        await request.Write("Forbidden", request.RequestAborted);
        return false;
    }
}
