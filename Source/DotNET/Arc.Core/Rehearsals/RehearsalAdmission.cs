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
/// server-sent event streams are all admitted the same way. A refused request is answered with <c>403</c> and the body
/// <c>{"refusal": "..."}</c> (<see cref="RehearsalWireForms"/>); for an authenticated caller the refusal is audited as
/// <see cref="AuditAction.RehearsalSelectionRefused"/>.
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
            if (!MatchesExpectation(request, resolution.Context!, out var effective))
            {
                request.SetStatusCode(HttpStatusCode.Conflict);
                await request.WriteResponseAsJson(new RehearsalMismatchResponse(RehearsalWireForms.RehearsalMismatch, effective), typeof(RehearsalMismatchResponse), request.RequestAborted);
                return false;
            }

            await RequestAudit.Admitted(request, resolution.Context!);
            return true;
        }

        logger.RehearsalRefused(resolution.RequestedRehearsal, refusal, request.Path);
        await AuditRefusal(request, resolution, refusal);
        request.SetStatusCode(HttpStatusCode.Forbidden);
        await request.WriteResponseAsJson(new RehearsalRefusalResponse(refusal.ToWire()), typeof(RehearsalRefusalResponse), request.RequestAborted);
        return false;
    }

    static bool MatchesExpectation(IHttpRequestContext request, RehearsalContext context, out string effective)
    {
        effective = context.Name?.Value ?? RehearsalWireForms.Production;
        var values = request is ICanReadForwardedIdentityRequest raw
            ? raw.GetHeaderValues(RehearsalHeaders.ExpectedRehearsal)
            : request.Headers.Where(_ => _.Key.Equals(RehearsalHeaders.ExpectedRehearsal, StringComparison.OrdinalIgnoreCase)).Select(_ => _.Value).ToArray();

        // Absent means the client made no claim. Anything else that is not exactly the effective rehearsal is a mismatch, including a
        // malformed or repeated header: the client asked for a guarantee, so a value Arc cannot honour must not run silently.
        return values.Count == 0 || (values.Count == 1 && string.Equals(values[0].Trim(), effective, StringComparison.OrdinalIgnoreCase));
    }

    static async Task AuditRefusal(IHttpRequestContext request, RehearsalResolution resolution, RehearsalRefusal refusal)
    {
        // An anonymous caller or a header that cannot name a rehearsal could otherwise write arbitrary entries into the audit trail.
        if (refusal == RehearsalRefusal.Malformed || request.User?.Identity?.IsAuthenticated != true)
        {
            return;
        }

        await RequestAudit.Record(request, new(
            AuditAction.RehearsalSelectionRefused,
            RequestAudit.SubjectOf(request.User),
            RequestAudit.TenantOf(request),
            resolution.RequestedRehearsal,
            Refusal: refusal.ToWire()));
    }
}
