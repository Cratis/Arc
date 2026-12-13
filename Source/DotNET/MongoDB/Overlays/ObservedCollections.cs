// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Represents the collections an observation of a collection watches: the collection itself, and in a rehearsal or
/// branch every collection the overlay reads from and the tombstones of the overlay.
/// </summary>
/// <param name="InDatabase">The watched collections in the database of the observed collection.</param>
/// <param name="Tombstones">The collections the tombstones of the layers are kept in; a rehearsal keeps them in a database of its own.</param>
public sealed record ObservedCollections(IReadOnlyList<CollectionNamespace> InDatabase, IReadOnlyList<CollectionNamespace> Tombstones)
{
    /// <summary>
    /// Get the collections an observation watches.
    /// </summary>
    /// <param name="collection">The observed <see cref="IMongoCollection{T}"/>.</param>
    /// <param name="overlay">The <see cref="ReadModelOverlay"/> the observation reads through.</param>
    /// <param name="tombstones">The <see cref="IMongoDBReadModelTombstones"/>, if any.</param>
    /// <typeparam name="T">The type of document.</typeparam>
    /// <returns>The <see cref="ObservedCollections"/>.</returns>
    public static ObservedCollections For<T>(IMongoCollection<T> collection, ReadModelOverlay overlay, IMongoDBReadModelTombstones? tombstones)
    {
        var observed = collection.CollectionNamespace;
        if (overlay.IsProduction)
        {
            return new([observed], []);
        }

        IReadOnlyList<CollectionNamespace> layers =
        [
            .. overlay.Layers.Select((_, layer) => new CollectionNamespace(observed.DatabaseNamespace, overlay.Apply(observed.CollectionName, layer))),
            observed
        ];
        IReadOnlyList<CollectionNamespace> removed = tombstones is null
            ? []
            : [.. overlay.Layers.Select(layer => tombstones.GetLocation(collection.Database, layer)).OfType<CollectionNamespace>().Distinct()];
        return new(layers, removed);
    }

    /// <summary>
    /// Check whether a change of the database of the observed collection concerns the observation.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <returns>True when the observation must apply it.</returns>
    public bool IsRelevant(ChangeStreamDocument<BsonDocument> change) =>
        RequiresResynchronization(change) ||
        (InDatabase.Any(_ => _.Equals(change.CollectionNamespace)) &&
        change.OperationType is
            ChangeStreamOperationType.Insert or
            ChangeStreamOperationType.Update or
            ChangeStreamOperationType.Replace or
            ChangeStreamOperationType.Delete);

    /// <summary>
    /// Check whether a change means the observation may have missed changes and must read everything again.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <returns>True when the stream was reopened, or a watched collection was dropped or renamed.</returns>
    public bool RequiresResynchronization(ChangeStreamDocument<BsonDocument> change) =>
        change.OperationType is ChangeStreamOperationType.Invalidate or ChangeStreamOperationType.DropDatabase ||
        (change.OperationType is ChangeStreamOperationType.Drop or ChangeStreamOperationType.Rename && InDatabase.Any(_ => _.Equals(change.CollectionNamespace))) ||
        (change.OperationType == ChangeStreamOperationType.Rename && InDatabase.Any(_ => _.Equals(change.RenameTo)));
}
