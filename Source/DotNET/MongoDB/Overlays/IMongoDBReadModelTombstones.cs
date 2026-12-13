// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Defines where the read model instances a rehearsal or branch removed are recorded.
/// </summary>
/// <remarks>
/// A rehearsal or branch that removes an instance it sees through from production records a tombstone for it, so the
/// instance stays hidden. The default implementation reads the tombstones Chronicle keeps; register another to read them
/// from somewhere else.
/// </remarks>
public interface IMongoDBReadModelTombstones
{
    /// <summary>
    /// Get the collection the tombstones of a layer are kept in, so an observation can watch it.
    /// </summary>
    /// <param name="readModels">The <see cref="IMongoDatabase"/> the read models are read from.</param>
    /// <param name="layer">The <see cref="ReadModelOverlayLayer"/>.</param>
    /// <returns>The <see cref="CollectionNamespace"/>, or <see langword="null"/> when there is none to watch.</returns>
    CollectionNamespace? GetLocation(IMongoDatabase readModels, ReadModelOverlayLayer layer);

    /// <summary>
    /// Get the canonical keys of the instances a layer removed from a collection.
    /// </summary>
    /// <param name="readModels">The <see cref="IMongoDatabase"/> the read models are read from.</param>
    /// <param name="layer">The <see cref="ReadModelOverlayLayer"/> of the rehearsal or branch.</param>
    /// <param name="collection">The name production has for the collection.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The canonical keys: the key as invariant text, such as a lowercase GUID.</returns>
    Task<IReadOnlyCollection<string>> GetRemoved(IMongoDatabase readModels, ReadModelOverlayLayer layer, string collection, CancellationToken cancellationToken = default);
}
