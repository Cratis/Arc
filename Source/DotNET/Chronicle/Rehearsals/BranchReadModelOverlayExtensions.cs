// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Chronicle.Branches;
using RehearsalName = Cratis.Arc.Rehearsals.RehearsalName;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Extension methods for reading the read models of a branch.
/// </summary>
public static class BranchReadModelOverlayExtensions
{
    /// <summary>
    /// The origin of a branch started from production.
    /// </summary>
    public const string MainOrigin = "Main";

    /// <summary>
    /// Get the <see cref="ReadModelOverlay"/> that reads the read models of a branch on top of those of its origin.
    /// </summary>
    /// <param name="branch">The <see cref="IBranch"/>.</param>
    /// <returns>The <see cref="ReadModelOverlay"/>; enter it with <see cref="IReadModelOverlays.Enter"/> to query the branch.</returns>
    /// <remarks>A branch of production reads production as it was at the fork point; a branch of a rehearsal sees the rehearsal live.</remarks>
    public static ReadModelOverlay GetReadModelOverlay(this IBranch branch) =>
        string.Equals(branch.Origin, MainOrigin, StringComparison.OrdinalIgnoreCase)
            ? ReadModelOverlay.ForBranch(branch.Id.Value, null, branch.ForkPoint.IsActualValue ? branch.ForkPoint.Value : null)
            : ReadModelOverlay.ForBranch(branch.Id.Value, new RehearsalName(branch.Origin), null);
}
