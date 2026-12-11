// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Names the options instances kept per rehearsal.
/// </summary>
public static class RehearsalOptionsNames
{
    /// <summary>
    /// The prefix of the name of the options of a rehearsal.
    /// </summary>
    public const string Prefix = "Cratis.Rehearsal.";

    /// <summary>
    /// Gets the name of the options instance of a rehearsal: <see cref="Options.DefaultName"/> for production.
    /// </summary>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <returns>The options name.</returns>
    public static string For(RehearsalName? rehearsal) => rehearsal is null ? Options.DefaultName : Prefix + rehearsal.PhysicalName;

    /// <summary>
    /// Gets the rehearsal an options name is for.
    /// </summary>
    /// <param name="name">The options name.</param>
    /// <returns>The rehearsal, or <see langword="null"/> when the name is not one of a rehearsal.</returns>
    public static RehearsalName? RehearsalOf(string? name) =>
        name?.StartsWith(Prefix, StringComparison.Ordinal) == true && RehearsalName.IsValid(name[Prefix.Length..])
            ? new RehearsalName(name[Prefix.Length..])
            : null;
}
