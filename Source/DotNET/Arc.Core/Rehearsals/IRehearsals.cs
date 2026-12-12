// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines the rehearsals the application declares.
/// </summary>
public interface IRehearsals
{
    /// <summary>
    /// Gets every declared rehearsal, ordered by name.
    /// </summary>
    IReadOnlyList<RehearsalDefinition> All { get; }

    /// <summary>
    /// Finds a declared rehearsal by name, without regard to case.
    /// </summary>
    /// <param name="name">The name to look for.</param>
    /// <param name="rehearsal">The declared rehearsal, when found.</param>
    /// <returns><see langword="true"/> if the rehearsal is declared; otherwise <see langword="false"/>.</returns>
    bool TryGet(string? name, [NotNullWhen(true)] out RehearsalDefinition? rehearsal);
}
