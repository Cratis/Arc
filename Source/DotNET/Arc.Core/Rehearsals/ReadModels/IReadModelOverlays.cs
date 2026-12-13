// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Defines the access to the <see cref="ReadModelOverlay"/> the queries of the current work read through.
/// </summary>
public interface IReadModelOverlays
{
    /// <summary>
    /// Gets the <see cref="ReadModelOverlay"/> of the current work: the one entered, otherwise that of the rehearsal the
    /// work runs in, otherwise production.
    /// </summary>
    ReadModelOverlay Current { get; }

    /// <summary>
    /// Read read models through an overlay until the returned scope is disposed, for instance those of a branch.
    /// </summary>
    /// <param name="overlay">The <see cref="ReadModelOverlay"/> to read through.</param>
    /// <returns>An <see cref="IDisposable"/> that leaves the overlay again.</returns>
    IDisposable Enter(ReadModelOverlay overlay);
}
