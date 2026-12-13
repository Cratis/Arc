// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Maps between production namespaces and the namespaces Chronicle addresses rehearsals and branches as.
/// </summary>
/// <remarks>
/// Chronicle addresses the rehearsal <c>Staging</c> of the namespace <c>acme</c> as <c>acme~staging</c>, a branch of
/// main as <c>acme~main~{suffix}</c> and a branch of the rehearsal as <c>acme~staging~{suffix}</c>. Namespace names of
/// their own never hold the separator.
/// </remarks>
public static class RehearsalNamespaces
{
    /// <summary>
    /// The character that separates a namespace from its rehearsal or branch.
    /// </summary>
    public const char Separator = '~';

    /// <summary>
    /// The segment naming main as the origin of a branch.
    /// </summary>
    public const string MainSegment = "main";

    /// <summary>
    /// Get the namespace a rehearsal of a production namespace is addressed as.
    /// </summary>
    /// <param name="production">The production <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>, or <see langword="null"/> for production.</param>
    /// <returns>The namespace unchanged for production, otherwise the namespace followed by the lowercased rehearsal.</returns>
    public static EventStoreNamespaceName For(EventStoreNamespaceName production, RehearsalName? rehearsal) =>
        rehearsal is null ? production : new($"{production.Value}{Separator}{rehearsal.PhysicalName}");

    /// <summary>
    /// Get the production namespace of a namespace.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, of production, a rehearsal or a branch.</param>
    /// <returns>The production namespace it belongs to.</returns>
    public static EventStoreNamespaceName ProductionOf(EventStoreNamespaceName @namespace)
    {
        var separator = @namespace.Value.IndexOf(Separator);
        return separator < 0 ? @namespace : new(@namespace.Value[..separator]);
    }

    /// <summary>
    /// Get the lowercased name of the rehearsal a namespace belongs to.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <returns>The lowercased rehearsal name for a rehearsal or a branch of it, otherwise <see langword="null"/>.</returns>
    public static string? RehearsalOf(EventStoreNamespaceName @namespace)
    {
        var segments = @namespace.Value.Split(Separator);
        if (segments.Length is < 2 or > 3 || segments[1].Length == 0)
        {
            return null;
        }

        return segments.Length == 3 && segments[1] == MainSegment ? null : segments[1];
    }

    /// <summary>
    /// Check whether a namespace addresses a branch, of main or of a rehearsal.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <returns>True for a branch.</returns>
    public static bool IsBranch(EventStoreNamespaceName @namespace) => @namespace.Value.Split(Separator).Length == 3;
}
