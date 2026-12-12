// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the outcome of resolving the rehearsal context of a request: accepted, or refused with a reason.
/// </summary>
/// <param name="Context">The accepted context, or <see langword="null"/> when refused.</param>
/// <param name="Refusal">Why the request was refused, or <see langword="null"/> when accepted.</param>
/// <param name="RequestedRehearsal">The rehearsal the request asked for, if any.</param>
/// <param name="OverridesDropped">Whether the request sent availability overrides it may not apply.</param>
public record RehearsalResolution(RehearsalContext? Context, RehearsalRefusal? Refusal, string? RequestedRehearsal, bool OverridesDropped = false)
{
    /// <summary>
    /// Gets a value indicating whether the request was refused.
    /// </summary>
    public bool IsRefused => Refusal is not null;

    /// <summary>
    /// Creates an accepted resolution.
    /// </summary>
    /// <param name="context">The accepted context.</param>
    /// <param name="overridesDropped">Whether overrides were dropped.</param>
    /// <returns>The <see cref="RehearsalResolution"/>.</returns>
    public static RehearsalResolution Accepted(RehearsalContext context, bool overridesDropped = false) =>
        new(context, null, context.Name?.Value, overridesDropped);

    /// <summary>
    /// Creates a refused resolution.
    /// </summary>
    /// <param name="refusal">Why the request was refused.</param>
    /// <param name="requestedRehearsal">The rehearsal the request asked for.</param>
    /// <returns>The <see cref="RehearsalResolution"/>.</returns>
    public static RehearsalResolution Refused(RehearsalRefusal refusal, string? requestedRehearsal) =>
        new(null, refusal, requestedRehearsal);
}
