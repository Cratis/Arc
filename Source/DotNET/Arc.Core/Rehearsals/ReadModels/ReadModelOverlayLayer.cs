// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Represents one layer of a <see cref="ReadModelOverlay"/>: a rehearsal, a branch of production or a branch of a rehearsal.
/// </summary>
/// <remarks>
/// <para>
/// The read models of every layer are in the namespace's read model database, named <c>{name}~{suffix}</c>.
/// </para>
/// <para>
/// What a layer removed is kept with its event store data, the way Chronicle lays it out. A rehearsal has an event store
/// database of its own, <c>{event store}+es+{namespace}~{rehearsal}</c>, with nothing suffixed in it. A branch keeps
/// suffixed collections and tables, <c>{name}~{branch}</c>, in the event store database of its origin: production's for a
/// branch of production, the rehearsal's for a branch of a rehearsal.
/// </para>
/// </remarks>
public sealed record ReadModelOverlayLayer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReadModelOverlayLayer"/> class.
    /// </summary>
    /// <param name="rehearsal">The physical (lowercased) name of the rehearsal the layer belongs to; <see langword="null"/> for a branch of production.</param>
    /// <param name="branch">The suffix of the branch, ten characters of lowercase base32; <see langword="null"/> for the rehearsal itself.</param>
    /// <exception cref="ReadModelOverlayLayerIsEmpty">Neither a rehearsal nor a branch is given.</exception>
    public ReadModelOverlayLayer(string? rehearsal, string? branch)
    {
        if (string.IsNullOrEmpty(rehearsal) && string.IsNullOrEmpty(branch))
        {
            throw new ReadModelOverlayLayerIsEmpty();
        }

        Rehearsal = string.IsNullOrEmpty(rehearsal) ? null : rehearsal;
        Branch = string.IsNullOrEmpty(branch) ? null : branch;
        Suffix = Rehearsal is null ? Branch! : Branch is null ? Rehearsal : $"{Rehearsal}{ReadModelOverlay.Separator}{Branch}";
    }

    /// <summary>
    /// Gets the physical (lowercased) name of the rehearsal the layer belongs to, or <see langword="null"/> for a branch of production.
    /// </summary>
    public string? Rehearsal { get; }

    /// <summary>
    /// Gets the suffix of the branch, or <see langword="null"/> for the rehearsal itself.
    /// </summary>
    public string? Branch { get; }

    /// <summary>
    /// Gets the suffix the read models of the layer are named with: the rehearsal, the branch, or <c>{rehearsal}~{branch}</c>.
    /// </summary>
    public string Suffix { get; }

    /// <summary>
    /// Get the layer of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="ReadModelOverlayLayer"/>.</returns>
    public static ReadModelOverlayLayer ForRehearsal(RehearsalName rehearsal) => new(rehearsal.PhysicalName, null);

    /// <summary>
    /// Get the layer of a branch.
    /// </summary>
    /// <param name="branch">The suffix of the branch.</param>
    /// <param name="rehearsal">The rehearsal the branch was started from, or <see langword="null"/> for a branch of production.</param>
    /// <returns>The <see cref="ReadModelOverlayLayer"/>.</returns>
    public static ReadModelOverlayLayer ForBranch(string branch, RehearsalName? rehearsal) => new(rehearsal?.PhysicalName, branch);

    /// <summary>
    /// Get the namespace whose event store database holds the event store data of the layer.
    /// </summary>
    /// <param name="namespace">The namespace production works in.</param>
    /// <returns><c>{namespace}~{rehearsal}</c> for a rehearsal and a branch of it; the namespace itself for a branch of production.</returns>
    public string GetEventStoreNamespace(string @namespace) =>
        Rehearsal is null ? @namespace : $"{@namespace}{ReadModelOverlay.Separator}{Rehearsal}";

    /// <summary>
    /// Get the name a collection or table of the event store has for the layer, within the database of <see cref="GetEventStoreNamespace"/>.
    /// </summary>
    /// <param name="name">The name the collection or table has in production.</param>
    /// <returns>The name followed by <c>~{branch}</c> for a branch; the name itself for a rehearsal.</returns>
    public string GetEventStoreName(string name) => Branch is null ? name : $"{name}{ReadModelOverlay.Separator}{Branch}";

    /// <inheritdoc/>
    public override string ToString() => Suffix;
}
