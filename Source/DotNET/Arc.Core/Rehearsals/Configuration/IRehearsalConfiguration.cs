// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Defines access to configuration as a rehearsal sees it: the values set for the rehearsal, falling back to production.
/// </summary>
/// <remarks>
/// A value for a rehearsal lives at <c>rehearsals:&lt;Name&gt;:&lt;key&gt;</c> beside the production key. Reading <c>&lt;key&gt;</c>
/// through the configuration of the rehearsal returns that value when it is set and the production value otherwise.
/// </remarks>
public interface IRehearsalConfiguration
{
    /// <summary>
    /// Gets the configuration of the rehearsal the current work runs in, or production.
    /// </summary>
    IConfiguration Current { get; }

    /// <summary>
    /// Gets the configuration as a rehearsal sees it.
    /// </summary>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <returns>The <see cref="IConfiguration"/>.</returns>
    IConfiguration For(RehearsalName? rehearsal);
}
