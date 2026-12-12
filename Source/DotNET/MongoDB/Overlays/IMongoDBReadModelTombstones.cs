// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
    /// Get the collection the tombstones are kept in, so an observation can watch it.
    /// </summary>
    /// <param name="readModels">The <see cref="IMongoDatabase"/> the read models are read from.</param>
    /// <returns>The <see cref="CollectionNamespace"/>, or <see langword="null"/> when there is none to watch.</returns>
    CollectionNamespace? GetLocation(IMongoDatabase readModels);

    /// <summary>
    /// Get the canonical keys of the instances a rehearsal or branch removed from a collection.
    /// </summary>
    /// <param name="readModels">The <see cref="IMongoDatabase"/> the read models are read from.</param>
    /// <param name="suffix">The suffix of the rehearsal or branch.</param>
    /// <param name="collection">The name production has for the collection.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The canonical keys: the key as invariant text, such as a lowercase GUID.</returns>
    Task<IReadOnlyCollection<string>> GetRemoved(IMongoDatabase readModels, string suffix, string collection, CancellationToken cancellationToken = default);
}
