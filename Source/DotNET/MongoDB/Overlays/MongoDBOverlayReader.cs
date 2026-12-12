// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Reads a collection through a <see cref="ReadModelOverlay"/>: finds, counts, aggregations and distinct values see the
/// read models of the rehearsal or branch on top of production's.
/// </summary>
/// <param name="collection">Production's <see cref="IMongoCollection{T}"/>.</param>
/// <param name="overlay">The <see cref="ReadModelOverlay"/> to read through.</param>
/// <param name="tombstones">The <see cref="IMongoDBReadModelTombstones"/> giving what each layer removed.</param>
/// <typeparam name="T">The type of document.</typeparam>
/// <remarks>
/// Every read runs as one aggregation (see <see cref="MongoDBOverlayPipeline"/>) followed by the stages the read asked
/// for: its filter, then its sort, skip and limit, then its projection. Index hints apply to production's collection only
/// and are left out.
/// </remarks>
public class MongoDBOverlayReader<T>(IMongoCollection<T> collection, ReadModelOverlay overlay, IMongoDBReadModelTombstones tombstones)
{
    /// <summary>
    /// Gets the <see cref="ReadModelOverlay"/> read through.
    /// </summary>
    public ReadModelOverlay Overlay => overlay;

    /// <summary>
    /// Gets the namespaces of the collections read: those of the layers, nearest first, then production's.
    /// </summary>
    public IReadOnlyList<CollectionNamespace> Namespaces =>
    [
        .. overlay.Suffixes.Select((_, layer) => new CollectionNamespace(collection.CollectionNamespace.DatabaseNamespace, overlay.Apply(collection.CollectionNamespace.CollectionName, layer))),
        collection.CollectionNamespace
    ];

    RenderArgs<T> RenderArgs => new(collection.DocumentSerializer, collection.Settings.SerializerRegistry);

    /// <summary>
    /// Find documents.
    /// </summary>
    /// <param name="session">The optional <see cref="IClientSessionHandle"/>.</param>
    /// <param name="filter">The <see cref="FilterDefinition{T}"/>.</param>
    /// <param name="options">The optional <see cref="FindOptions{T, TProjection}"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <typeparam name="TProjection">The type of the result.</typeparam>
    /// <returns>An <see cref="IAsyncCursor{T}"/> over the results.</returns>
    public async Task<IAsyncCursor<TProjection>> Find<TProjection>(IClientSessionHandle? session, FilterDefinition<T> filter, FindOptions<T, TProjection>? options, CancellationToken cancellationToken)
    {
        var (stages, output) = FindStages(await Stages(cancellationToken), filter, options);
        return await Aggregate(session, stages, output, ForFind(options), cancellationToken);
    }

    /// <summary>
    /// Count documents.
    /// </summary>
    /// <param name="session">The optional <see cref="IClientSessionHandle"/>.</param>
    /// <param name="filter">The <see cref="FilterDefinition{T}"/>.</param>
    /// <param name="options">The optional <see cref="CountOptions"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The number of documents.</returns>
    public async Task<long> Count(IClientSessionHandle? session, FilterDefinition<T> filter, CountOptions? options, CancellationToken cancellationToken)
    {
        var stages = await Stages(cancellationToken);
        stages.Add(new("$match", filter.Render(RenderArgs)));
        if (options?.Skip is { } skip)
        {
            stages.Add(new("$skip", skip));
        }

        if (options?.Limit is { } limit && limit > 0)
        {
            stages.Add(new("$limit", limit));
        }

        stages.Add(new("$count", "count"));
        var aggregateOptions = new AggregateOptions { AllowDiskUse = true, Collation = options?.Collation, MaxTime = options?.MaxTime, Comment = options?.Comment };
        using var cursor = await Aggregate(session, stages, BsonDocumentSerializer.Instance, aggregateOptions, cancellationToken);
        var result = await cursor.FirstOrDefaultAsync(cancellationToken);
        return result?["count"].ToInt64() ?? 0;
    }

    /// <summary>
    /// Run an aggregation.
    /// </summary>
    /// <param name="session">The optional <see cref="IClientSessionHandle"/>.</param>
    /// <param name="pipeline">The <see cref="PipelineDefinition{T, TResult}"/> to run on the overlaid collection.</param>
    /// <param name="options">The optional <see cref="AggregateOptions"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <returns>An <see cref="IAsyncCursor{T}"/> over the results.</returns>
    public async Task<IAsyncCursor<TResult>> Aggregate<TResult>(IClientSessionHandle? session, PipelineDefinition<T, TResult> pipeline, AggregateOptions? options, CancellationToken cancellationToken)
    {
        var rendered = pipeline.Render(RenderArgs);
        var stages = await Stages(cancellationToken);
        stages.AddRange(rendered.Documents);
        var aggregateOptions = options ?? new AggregateOptions();
        aggregateOptions.AllowDiskUse ??= true;
        aggregateOptions.Hint = null;
        return await Aggregate(session, stages, rendered.OutputSerializer, aggregateOptions, cancellationToken);
    }

    /// <summary>
    /// Get the distinct values of a field.
    /// </summary>
    /// <param name="session">The optional <see cref="IClientSessionHandle"/>.</param>
    /// <param name="field">The <see cref="FieldDefinition{T, TField}"/>.</param>
    /// <param name="filter">The <see cref="FilterDefinition{T}"/>.</param>
    /// <param name="options">The optional <see cref="DistinctOptions"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <typeparam name="TField">The type of the field.</typeparam>
    /// <returns>An <see cref="IAsyncCursor{T}"/> over the values.</returns>
    /// <remarks>Like MongoDB's distinct, the elements of an array are values of their own, and a missing field is no value.</remarks>
    public async Task<IAsyncCursor<TField>> Distinct<TField>(IClientSessionHandle? session, FieldDefinition<T, TField> field, FilterDefinition<T> filter, DistinctOptions? options, CancellationToken cancellationToken)
    {
        var rendered = field.Render(RenderArgs);
        var stages = await Stages(cancellationToken);
        stages.Add(new("$match", filter.Render(RenderArgs)));
        stages.Add(new("$unwind", $"${rendered.FieldName}"));
        stages.Add(new("$group", new BsonDocument("_id", $"${rendered.FieldName}")));
        var aggregateOptions = new AggregateOptions { AllowDiskUse = true, Collation = options?.Collation, MaxTime = options?.MaxTime, Comment = options?.Comment };
        using var cursor = await Aggregate(session, stages, BsonDocumentSerializer.Instance, aggregateOptions, cancellationToken);
        var values = new List<TField>();
        foreach (var document in await cursor.ToListAsync(cancellationToken))
        {
            values.Add(Deserialize(rendered.FieldSerializer, document["_id"]));
        }

        return new BufferedCursor<TField>(values);
    }

    static TValue Deserialize<TValue>(IBsonSerializer<TValue> serializer, BsonValue value)
    {
        using var reader = new global::MongoDB.Bson.IO.BsonDocumentReader(new BsonDocument("value", value));
        reader.ReadStartDocument();
        reader.ReadName();
        return serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader));
    }

    static AggregateOptions ForFind<TProjection>(FindOptions<T, TProjection>? options) => new()
    {
        AllowDiskUse = true,
        BatchSize = options?.BatchSize,
        Collation = options?.Collation,
        Comment = options?.Comment,
        Let = options?.Let,
        MaxTime = options?.MaxTime
    };

    (List<BsonDocument> Stages, IBsonSerializer<TProjection> Output) FindStages<TProjection>(List<BsonDocument> stages, FilterDefinition<T> filter, FindOptions<T, TProjection>? options)
    {
        var args = RenderArgs;
        stages.Add(new("$match", filter.Render(args)));
        if (options?.Sort is { } sort)
        {
            stages.Add(new("$sort", sort.Render(args)));
        }

        if (options?.Skip is { } skip && skip > 0)
        {
            stages.Add(new("$skip", skip));
        }

        if (options?.Limit is { } limit && limit != 0)
        {
            stages.Add(new("$limit", Math.Abs(limit)));
        }

        if (options?.Projection is not { } projection)
        {
            return (stages, (IBsonSerializer<TProjection>)collection.DocumentSerializer);
        }

        var rendered = projection.Render(args);
        if (rendered.Document is { } document)
        {
            stages.Add(new("$project", document));
        }

        return (stages, rendered.ProjectionSerializer);
    }

    async Task<List<BsonDocument>> Stages(CancellationToken cancellationToken)
    {
        var name = collection.CollectionNamespace.CollectionName;
        var removed = new List<IReadOnlyCollection<BsonValue>>(overlay.Suffixes.Count);
        foreach (var suffix in overlay.Suffixes)
        {
            var keys = await tombstones.GetRemoved(collection.Database, suffix, name, cancellationToken);
            removed.Add(MongoDBOverlayKeys.ToIds(typeof(T), keys));
        }

        return [.. MongoDBOverlayPipeline.For(name, overlay, removed)];
    }

    Task<IAsyncCursor<TResult>> Aggregate<TResult>(IClientSessionHandle? session, List<BsonDocument> stages, IBsonSerializer<TResult> output, AggregateOptions options, CancellationToken cancellationToken)
    {
        var pipeline = PipelineDefinition<T, TResult>.Create(stages, output);
        return session is null
            ? collection.AggregateAsync(pipeline, options, cancellationToken)
            : collection.AggregateAsync(session, pipeline, options, cancellationToken);
    }
}
