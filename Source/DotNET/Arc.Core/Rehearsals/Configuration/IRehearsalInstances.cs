// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Defines access to one instance of a service per rehearsal, each created from the configuration of its rehearsal.
/// </summary>
/// <typeparam name="TService">The type of the service.</typeparam>
public interface IRehearsalInstances<out TService>
    where TService : class
{
    /// <summary>
    /// Gets the instance for the rehearsal the current work runs in, or production.
    /// </summary>
    TService Current { get; }

    /// <summary>
    /// Gets the instance for a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The rehearsal, or <see langword="null"/> for production.</param>
    /// <returns>The instance.</returns>
    /// <exception cref="RehearsalNotAllowed">The rehearsal is not declared.</exception>
    TService For(RehearsalName? rehearsal);
}
