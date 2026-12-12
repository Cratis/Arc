// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Builds the aggregation stages that read a collection through a <see cref="ReadModelOverlay"/>.
/// </summary>
/// <remarks>
/// <para>
/// The stages run on production's collection. Its documents, less those a layer removed (and, for a branch of production,
/// those changed after the fork point), are unioned with each layer's collection, <c>{collection}~{suffix}</c>, less what
/// a nearer layer removed. Every document is marked with its layer, and of the documents sharing an <c>_id</c> the one of
/// the nearest layer is kept: the rehearsal's or branch's version shadows production's.
/// </para>
/// <para>
/// Only then are the query's filter, sort, skip and limit applied, so a document a layer changed is filtered on what the
/// layer has, never on what production has, and paging and counts see the overlaid collection.
/// </para>
/// </remarks>
public static class MongoDBOverlayPipeline
{
    /// <summary>
    /// The field each document is marked with the index of its layer in, production being the highest.
    /// </summary>
    public const string LayerField = "__cratisOverlayLayer";

    /// <summary>
    /// The field Chronicle keeps the sequence number of the last event an instance handled in.
    /// </summary>
    public const string LastHandledEventSequenceNumberField = "__lastHandledEventSequenceNumber";

    const string DocumentField = "__cratisOverlayDocument";

    /// <summary>
    /// Build the stages.
    /// </summary>
    /// <param name="collection">The name production has for the collection.</param>
    /// <param name="overlay">The <see cref="ReadModelOverlay"/> to read through.</param>
    /// <param name="removed">The identifiers each layer removed, nearest layer first.</param>
    /// <returns>The stages, to be followed by those of the query.</returns>
    public static IReadOnlyList<BsonDocument> For(string collection, ReadModelOverlay overlay, IReadOnlyList<IReadOnlyCollection<BsonValue>> removed)
    {
        var layers = overlay.Suffixes.Count;
        var stages = new List<BsonDocument>();
        stages.AddRange(Without(removed.Take(layers).SelectMany(_ => _)));
        if (overlay.ForkPoint is { } forkPoint)
        {
            stages.Add(new("$match", new BsonDocument("$or", new BsonArray
            {
                new BsonDocument(LastHandledEventSequenceNumberField, new BsonDocument("$exists", false)),
                new BsonDocument(LastHandledEventSequenceNumberField, new BsonDocument("$lte", (long)Math.Min(forkPoint, long.MaxValue)))
            })));
        }

        stages.Add(Mark(layers));
        for (var layer = 0; layer < layers; layer++)
        {
            var pipeline = new BsonArray(Without(removed.Take(layer).SelectMany(_ => _))) { Mark(layer) };
            stages.Add(new("$unionWith", new BsonDocument
            {
                { "coll", overlay.Apply(collection, layer) },
                { "pipeline", pipeline }
            }));
        }

        stages.Add(new("$sort", new BsonDocument { { "_id", 1 }, { LayerField, 1 } }));
        stages.Add(new("$group", new BsonDocument
        {
            { "_id", "$_id" },
            { DocumentField, new BsonDocument("$first", "$$ROOT") }
        }));
        stages.Add(new("$replaceWith", $"${DocumentField}"));
        stages.Add(new("$unset", LayerField));
        return stages;
    }

    static BsonDocument Mark(int layer) => new("$set", new BsonDocument(LayerField, layer));

    static IEnumerable<BsonDocument> Without(IEnumerable<BsonValue> ids)
    {
        var all = new BsonArray(ids.Distinct());
        return all.Count == 0 ? [] : [new("$match", new BsonDocument("_id", new BsonDocument("$nin", all)))];
    }
}
