// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using ChronicleRehearsalName = Cratis.Chronicle.Branches.RehearsalName;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Represents an implementation of <see cref="IChronicleRehearsals"/>.
/// </summary>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="client">The <see cref="IChronicleClient"/> opening production's event store for a namespace.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
/// <param name="branchesOf">Gives the <see cref="IBranches"/> of an event store.</param>
[IgnoreConvention]
public class ChronicleRehearsals(
    IRehearsals rehearsals,
    IChronicleClient client,
    ILogger<ChronicleRehearsals> logger,
    Func<IEventStore, IBranches> branchesOf) : IChronicleRehearsals
{
    readonly ConcurrentDictionary<(string EventStore, string Namespace, string Rehearsal), Lazy<Task>> _registrations = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleRehearsals"/> class.
    /// </summary>
    /// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
    /// <param name="client">The <see cref="IChronicleClient"/> opening production's event store for a namespace.</param>
    /// <param name="logger">The <see cref="ILogger"/>.</param>
    public ChronicleRehearsals(IRehearsals rehearsals, IChronicleClient client, ILogger<ChronicleRehearsals> logger)
        : this(rehearsals, client, logger, eventStore => eventStore.Branches)
    {
    }

    /// <inheritdoc/>
    public async Task RegisterAll(EventStoreName eventStore, EventStoreNamespaceName @namespace, CancellationToken cancellationToken = default)
    {
        var production = RehearsalNamespaces.ProductionOf(@namespace);
        foreach (var rehearsal in rehearsals.All)
        {
            await Register(eventStore, production, rehearsal, cancellationToken);
            try
            {
                await client.GetEventStore(eventStore, RehearsalNamespaces.For(production, rehearsal.Name)).WaitAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.RehearsalEventStoreCouldNotBeOpened(rehearsal.Name.Value, production.Value, ex);
            }
        }
    }

    /// <inheritdoc/>
    public Task EnsureRegistered(IEventStore eventStore, CancellationToken cancellationToken = default)
    {
        if (RehearsalNamespaces.RehearsalOf(eventStore.Namespace) is not { } physical ||
            !rehearsals.TryGet(physical, out var rehearsal))
        {
            return Task.CompletedTask;
        }

        return Register(eventStore.Name, RehearsalNamespaces.ProductionOf(eventStore.Namespace), rehearsal, cancellationToken);
    }

    async Task Register(EventStoreName eventStore, EventStoreNamespaceName production, RehearsalDefinition rehearsal, CancellationToken cancellationToken)
    {
        var key = (eventStore.Value, production.Value, rehearsal.Name.PhysicalName);
        var registration = _registrations.GetOrAdd(
            key,
            static (_, registration) => new(() => registration.Owner.RegisterWithChronicle(registration.EventStore, registration.Production, registration.Rehearsal)),
            (Owner: this, EventStore: eventStore, Production: production, Rehearsal: rehearsal));
        try
        {
            await registration.Value.WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Forget the failed attempt so the next use tries again; Chronicle registers the rehearsal on its first
            // append anyway, with merging off, so the work goes on.
            _registrations.TryRemove(new KeyValuePair<(string, string, string), Lazy<Task>>(key, registration));
            logger.RehearsalCouldNotBeRegistered(rehearsal.Name.Value, production.Value, ex);
        }
    }

    async Task RegisterWithChronicle(EventStoreName eventStore, EventStoreNamespaceName production, RehearsalDefinition rehearsal)
    {
        var store = await client.GetEventStore(eventStore, production);
        await branchesOf(store).RegisterRehearsal(new ChronicleRehearsalName(rehearsal.Name.Value), rehearsal.Chronicle.AllowMerge);
        logger.RehearsalRegistered(rehearsal.Name.Value, production.Value, rehearsal.Chronicle.AllowMerge);
    }
}
