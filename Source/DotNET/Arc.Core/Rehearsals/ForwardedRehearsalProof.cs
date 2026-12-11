// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Identity;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the rehearsal headers a verified v3 forwarded identity proof covers for one request.
/// </summary>
/// <remarks>
/// A v3 proof covers the headers whether or not they are present: an absent rehearsal header is a proven production request.
/// A v1 proof records nothing, so its rehearsal headers are never trusted.
/// </remarks>
/// <param name="Rehearsal">The proven rehearsal, or <see langword="null"/> for production.</param>
/// <param name="AvailabilityOverrides">The proven availability overrides, if any.</param>
/// <param name="AvailabilityOverridePermission">The proven override permission as written by AuthProxy, if any.</param>
internal sealed record ForwardedRehearsalProof(string? Rehearsal, string? AvailabilityOverrides, string? AvailabilityOverridePermission)
{
    static readonly object _itemKey = new();

    /// <summary>
    /// Records what a verified proof covers, replacing anything recorded before for the request.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="envelope">The verified envelope.</param>
    /// <param name="headers">The covered and verified header values.</param>
    internal static void Record(IHttpRequestContext context, ForwardedIdentityEnvelope envelope, IReadOnlyDictionary<string, string> headers)
    {
        Clear(context);
        if (!envelope.CoversRehearsal)
        {
            return;
        }

        lock (context.Items)
        {
            context.Items[_itemKey] = new ForwardedRehearsalProof(
                Value(headers, RehearsalHeaders.Rehearsal),
                Value(headers, RehearsalHeaders.AvailabilityOverrides),
                Value(headers, RehearsalHeaders.AvailabilityOverridePermission));
        }
    }

    /// <summary>
    /// Forgets what a proof covered for the request.
    /// </summary>
    /// <param name="context">The request.</param>
    internal static void Clear(IHttpRequestContext context)
    {
        lock (context.Items)
        {
            context.Items.Remove(_itemKey);
        }
    }

    /// <summary>
    /// Gets what a verified proof covers for the request.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns>The <see cref="ForwardedRehearsalProof"/>, or <see langword="null"/> when no v3 proof was verified.</returns>
    internal static ForwardedRehearsalProof? From(IHttpRequestContext context)
    {
        lock (context.Items)
        {
            return context.Items.TryGetValue(_itemKey, out var proof) ? proof as ForwardedRehearsalProof : null;
        }
    }

    static string? Value(IReadOnlyDictionary<string, string> headers, string name) =>
        headers.FirstOrDefault(_ => _.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value is { Length: > 0 } value ? value : null;
}
