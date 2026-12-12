// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Defines access to options bound for each rehearsal, falling back to production.
/// </summary>
/// <typeparam name="TOptions">The type of the options.</typeparam>
public interface IRehearsalOptions<out TOptions>
    where TOptions : class
{
    /// <summary>
    /// Gets the options of the rehearsal the current work runs in, or production.
    /// </summary>
    TOptions Current { get; }

    /// <summary>
    /// Gets the options of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <returns>The options.</returns>
    TOptions For(RehearsalName? rehearsal);
}
