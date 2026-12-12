// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Represents an <see cref="IEventStoreAccessor"/> that registers the rehearsal of the event store it gives, before
/// anything is appended to it.
/// </summary>
/// <param name="inner">The <see cref="IEventStoreAccessor"/> Chronicle registered.</param>
/// <param name="rehearsals">The <see cref="IChronicleRehearsals"/> registering the rehearsal.</param>
[IgnoreConvention]
public class RehearsalEventStoreAccessor(IEventStoreAccessor inner, IChronicleRehearsals rehearsals) : IEventStoreAccessor
{
    /// <inheritdoc/>
    public EventStoreNamespaceName Namespace => inner.Namespace;

    /// <inheritdoc/>
    public async Task<IEventStore> GetEventStore(CancellationToken cancellationToken = default)
    {
        var eventStore = await inner.GetEventStore(cancellationToken);
        await rehearsals.EnsureRegistered(eventStore, cancellationToken);
        return eventStore;
    }
}
