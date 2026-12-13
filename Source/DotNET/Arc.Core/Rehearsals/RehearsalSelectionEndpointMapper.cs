// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Auditing;
using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Maps <c>GET /.cratis/rehearsals/selectable</c>, which AuthProxy calls with the signed identity of a caller to confirm a selection.
/// </summary>
public static class RehearsalSelectionEndpointMapper
{
    /// <summary>
    /// The route of the confirmation endpoint.
    /// </summary>
    public const string Route = "/.cratis/rehearsals/selectable";

    const string EndpointName = "GetSelectableRehearsals";

    /// <summary>
    /// Maps the confirmation endpoint when rehearsal switching is allowed.
    /// </summary>
    /// <param name="mapper">The <see cref="IEndpointMapper"/>.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <remarks>
    /// The endpoint requires an authenticated caller. <c>purpose</c> is <c>select</c> or <c>revalidate</c>, so only real changes are
    /// audited; <c>rehearsal</c> names the rehearsal being selected or revalidated. The override permission is the one inside
    /// that rehearsal, and when the caller may not select it the answer carries the <c>refusal</c>.
    /// </remarks>
    public static void MapRehearsalSelectionEndpoint(this IEndpointMapper mapper, IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetService<IOptions<ArcOptions>>()?.Value ?? new ArcOptions();
        if (!RehearsalSelection.IsOffered(options.Switching) || mapper.EndpointExists(EndpointName))
        {
            return;
        }

        var metadata = new EndpointMetadata(
            EndpointName,
            "Get the rehearsals the caller may select and how far it may override availability",
            ["Cratis Rehearsals"],
            AllowAnonymous: false,
            ResponseType: typeof(SelectableRehearsals))
        {
            RequireAuthentication = true
        };

        mapper.MapGet(Route, Handle, metadata);
    }

    /// <summary>
    /// Audits a confirmation: confirmed and refused selections, and refused revalidations.
    /// </summary>
    /// <param name="context">The request, whose <c>rehearsal</c> query value names the rehearsal.</param>
    /// <param name="purpose">The <see cref="SelectionPurpose"/>.</param>
    /// <param name="selectable">What the caller may select.</param>
    /// <returns>A task for continuation.</returns>
    internal static async Task Audit(IHttpRequestContext context, SelectionPurpose purpose, SelectableRehearsals selectable)
    {
        if (!context.Query.TryGetValue("rehearsal", out var rehearsal) || string.IsNullOrWhiteSpace(rehearsal))
        {
            return;
        }

        var confirmed = selectable.Rehearsals.Contains(rehearsal, StringComparer.OrdinalIgnoreCase);
        AuditAction? action = (purpose, confirmed) switch
        {
            (SelectionPurpose.Select, true) => AuditAction.RehearsalSelectionConfirmed,
            (SelectionPurpose.Select, false) => AuditAction.RehearsalSelectionRefused,
            (SelectionPurpose.Revalidate, false) => AuditAction.RehearsalRevalidationRefused,
            _ => null
        };

        if (action is { } audited)
        {
            // Only a valid name is recorded, so a caller cannot write arbitrary text into the audit trail.
            var name = RehearsalName.IsValid(rehearsal) ? rehearsal : null;
            var refusal = confirmed ? null : selectable.Refusal ?? RehearsalWireForms.Forbidden;
            await RequestAudit.Record(context, new(audited, RequestAudit.SubjectOf(context.User), RequestAudit.TenantOf(context), name, selectable.OverridePermission, refusal));
        }
    }

    static async Task Handle(IHttpRequestContext context)
    {
        context.SetNoStoreResponseHeaders();
        if (!TryReadPurpose(context, out var purpose))
        {
            context.SetStatusCode(HttpStatusCode.BadRequest);
            return;
        }

        var selection = context.RequestServices.GetRequiredService<RehearsalSelection>();
        context.Query.TryGetValue("rehearsal", out var requested);
        var selectable = await selection.For(context.User, requested, context.RequestAborted);
        await Audit(context, purpose, selectable);
        await context.WriteResponseAsJson(selectable, typeof(SelectableRehearsals), context.RequestAborted);
    }

    static bool TryReadPurpose(IHttpRequestContext context, out SelectionPurpose purpose)
    {
        purpose = SelectionPurpose.Select;
        if (!context.Query.TryGetValue("purpose", out var value))
        {
            return false;
        }

        switch (value)
        {
            case "select":
                purpose = SelectionPurpose.Select;
                return true;
            case "revalidate":
                purpose = SelectionPurpose.Revalidate;
                return true;
            default:
                return false;
        }
    }
}
