// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Defines the registration of the application's declared rehearsals with Chronicle.
/// </summary>
/// <remarks>
/// Chronicle keeps a catalog of rehearsals per namespace. Registering a rehearsal records whether it may be merged into
/// production, which is off unless the declaration opts in with <c>Chronicle(c => c.AllowMerge())</c>.
/// </remarks>
public interface IChronicleRehearsals
{
    /// <summary>
    /// Register every declared rehearsal in a production namespace and open its event store, so its reactors and
    /// projections run.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The production <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task RegisterAll(EventStoreName eventStore, EventStoreNamespaceName @namespace, CancellationToken cancellationToken = default);

    /// <summary>
    /// Make sure the rehearsal an event store is addressed in is registered with its declared merge setting, once per
    /// namespace.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStore"/>, of production, a rehearsal or a branch.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Does nothing for production, a branch of main or a rehearsal the application does not declare. A registration
    /// that fails is logged and tried again the next time; it never fails the work, since Chronicle registers a rehearsal
    /// it does not know yet the first time it is appended to, with merging off.
    /// </remarks>
    Task EnsureRegistered(IEventStore eventStore, CancellationToken cancellationToken = default);
}
