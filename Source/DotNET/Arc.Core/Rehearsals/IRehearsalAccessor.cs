// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines access to the rehearsal the current work runs in.
/// </summary>
public interface IRehearsalAccessor
{
    /// <summary>
    /// Gets the rehearsal context of the current work: the scope entered in code, otherwise the current request, otherwise production.
    /// </summary>
    /// <exception cref="RehearsalNotAllowed">The current request asks for a rehearsal it is not allowed to run in.</exception>
    RehearsalContext Current { get; }

    /// <summary>
    /// Runs the work that follows in a rehearsal, for work outside a request such as a reactor handling an event of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <returns>An <see cref="IDisposable"/> that leaves the scope.</returns>
    IDisposable Enter(RehearsalDefinition? rehearsal);
}
