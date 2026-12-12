// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;
using Cratis.DependencyInjection;
using ChronicleRehearsalName = Cratis.Chronicle.Branches.RehearsalName;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Represents the <see cref="IBranches"/> an application works with: those of the production namespace, with branches
/// started from the rehearsal the work runs in.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> of the current work, in production or a rehearsal.</param>
/// <param name="client">The <see cref="IChronicleClient"/> opening production's event store.</param>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="branchesOf">Gives the <see cref="IBranches"/> of an event store.</param>
/// <remarks>
/// Chronicle keeps the catalog of rehearsals and branches in the production namespace, so every call goes there. A branch
/// started while the work runs in the rehearsal <c>Staging</c> is a branch of <c>Staging</c>: it sees the rehearsal, not
/// production. <see cref="IBranch.GetEventStore"/> gives the event store to work in the branch.
/// </remarks>
[IgnoreConvention]
public class RehearsalBranches(IEventStore eventStore, IChronicleClient client, IRehearsals rehearsals, Func<IEventStore, IBranches> branchesOf) : IBranches
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RehearsalBranches"/> class.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStore"/> of the current work, in production or a rehearsal.</param>
    /// <param name="client">The <see cref="IChronicleClient"/> opening production's event store.</param>
    /// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
    public RehearsalBranches(IEventStore eventStore, IChronicleClient client, IRehearsals rehearsals)
        : this(eventStore, client, rehearsals, store => store.Branches)
    {
    }

    /// <inheritdoc/>
    public async Task RegisterRehearsal(ChronicleRehearsalName rehearsal, bool allowMerge = false, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).RegisterRehearsal(rehearsal, allowMerge, cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="BranchCannotStartInABranch">The work runs in a branch.</exception>
    public async Task<IBranch> Start(BranchName name, BranchId id, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default)
    {
        if (RehearsalNamespaces.IsBranch(eventStore.Namespace))
        {
            throw new BranchCannotStartInABranch(name, eventStore.Namespace);
        }

        var production = await Production(cancellationToken);
        return CurrentRehearsal() is { } rehearsal
            ? await production.Start(name, id, rehearsal, lease, tags, cancellationToken)
            : await production.Start(name, id, lease, tags, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IBranch> Start(BranchName name, BranchId id, ChronicleRehearsalName rehearsal, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).Start(name, id, rehearsal, lease, tags, cancellationToken);

    /// <inheritdoc/>
    public async Task<IBranch?> Get(BranchName name, BranchId id, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).Get(name, id, cancellationToken);

    /// <inheritdoc/>
    public async Task<IEnumerable<IBranch>> GetOpen(BranchName name, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).GetOpen(name, cancellationToken);

    /// <inheritdoc/>
    public async Task<IEventStore> ForRehearsal(ChronicleRehearsalName rehearsal, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).ForRehearsal(rehearsal, cancellationToken);

    /// <inheritdoc/>
    public async Task MergeRehearsal(ChronicleRehearsalName rehearsal, IEnumerable<EventSequenceNumber>? events = default, CancellationToken cancellationToken = default) =>
        await (await Production(cancellationToken)).MergeRehearsal(rehearsal, events, cancellationToken);

    ChronicleRehearsalName? CurrentRehearsal()
    {
        if (RehearsalNamespaces.RehearsalOf(eventStore.Namespace) is not { } physical)
        {
            return null;
        }

        return new(rehearsals.TryGet(physical, out var rehearsal) ? rehearsal.Name.Value : physical);
    }

    async Task<IBranches> Production(CancellationToken cancellationToken)
    {
        var production = RehearsalNamespaces.ProductionOf(eventStore.Namespace);
        var store = production == eventStore.Namespace
            ? eventStore
            : await client.GetEventStore(eventStore.Name, production).WaitAsync(cancellationToken);
        return branchesOf(store);
    }
}
