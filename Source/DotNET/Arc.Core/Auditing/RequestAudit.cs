// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Security.Claims;
using Cratis.Arc.Http;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Auditing;

/// <summary>
/// Audits the rehearsal context of requests and tags their spans.
/// </summary>
internal static class RequestAudit
{
    /// <summary>
    /// Tags the span of an admitted request and audits what is not the default.
    /// </summary>
    /// <param name="request">The admitted request.</param>
    /// <param name="context">Its rehearsal context.</param>
    /// <returns>A task for continuation.</returns>
    internal static async Task Admitted(IHttpRequestContext request, RehearsalContext context)
    {
        var tenant = TenantOf(request);
        AuditTelemetry.Tag(Activity.Current, tenant, context.Name?.Value, context.IsNonDefault);
        if (!context.IsNonDefault)
        {
            return;
        }

        var subject = SubjectOf(request.User);
        if (context.Rehearsal is not null && context.Trust is RehearsalTrust.Development or RehearsalTrust.Policy)
        {
            await Record(request, new(AuditAction.NonDefaultContextAccepted, subject, tenant, context.Name?.Value, context.Trust.ToString()));
        }

        if (context.AvailabilityOverrides is not null && context.OverridePermission != AvailabilityOverridePermission.None)
        {
            await Record(request, new(AuditAction.AvailabilityOverridesUsed, subject, tenant, context.Name?.Value, context.OverridePermission.ToWire()));
        }
    }

    /// <summary>
    /// Records an audited action for a request. A failure to record is logged and never fails the request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="record">The <see cref="AuditRecord"/>.</param>
    /// <returns>A task for continuation.</returns>
    internal static async Task Record(IHttpRequestContext request, AuditRecord record)
    {
        if (request.RequestServices?.GetService<IAudit>() is not { } audit)
        {
            return;
        }

        try
        {
            await audit.Record(record);
        }
        catch (Exception ex)
        {
            var logger = request.RequestServices.GetService<ILoggerFactory>()?.CreateLogger(AuditTelemetry.Category) ?? NullLogger.Instance;
            logger.AuditFailed(record.Action, ex);
        }
    }

    /// <summary>
    /// Gets the subject of a caller: its name identifier, its <c>sub</c> claim, or its name.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>The subject, or <see langword="null"/> for an anonymous caller.</returns>
    internal static string? SubjectOf(ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated != true
            ? null
            : principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value ?? principal.Identity.Name;

    /// <summary>
    /// Gets the tenant of a request when it is already known, without resolving it.
    /// </summary>
    /// <remarks>
    /// Resolving the tenant checks membership and can refuse the request, so auditing never causes it: a request that does not
    /// need a tenant must not be refused for one. Command and query spans carry <c>cratis.tenant</c> once the tenant is resolved.
    /// </remarks>
    /// <param name="request">The request.</param>
    /// <returns>The tenant, or <see langword="null"/> when it is not known yet.</returns>
    internal static string? TenantOf(IHttpRequestContext request)
    {
        var tenant = request.RequestServices?.GetService<ITenantIdAccessor>() is TenantIdAccessor accessor
            ? accessor.ExplicitTenant ?? accessor.Cached
            : null;
        return tenant is null || tenant == TenantId.NotSet ? null : tenant.Value;
    }
}
