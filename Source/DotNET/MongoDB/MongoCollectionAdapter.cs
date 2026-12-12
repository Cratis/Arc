// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.Overlays;
using Cratis.Arc.MongoDB.Sinks;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using MongoDB.Driver.Search;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Represents an adapter for <see cref="IMongoCollection{T}"/> to overcome shortcomings of open generic service registrations with the default ServiceCollection registrations.
/// </summary>
/// <typeparam name="T">Type of model.</typeparam>
/// <remarks>
/// With the default registrations in ServiceCollection, it is not possible to register an open generic service with a factory that resolves the type arguments from a context.
/// The factory is represented as a <see cref="Func{TServiceProvider, TResult}"/> giving you the <see cref="IServiceProvider"/> and not the context with the service being resolved which would enable us
/// to get the generic argument and resolve the correct <see cref="IMongoCollection{T}"/> type from the <see cref="IMongoDatabase"/>.
/// However, it is supported to do a service registration with open generics without a factory. So instead we put this in between and just forward the calls to the actual <see cref="IMongoCollection{T}"/>
/// which we resolve from the <see cref="IMongoDatabase"/> coming as a dependency.
/// </remarks>
/// <param name="database"><see cref="IMongoDatabase"/> to use.</param>
public class MongoCollectionAdapter<T>(IMongoDatabase database) : IMongoCollection<T>
{
    readonly IMongoCollection<T> _collection = database.GetCollection<T>();
    readonly IReadModelOverlays? _overlays;
    readonly IMongoDBReadModelTombstones? _tombstones;
    MongoDBOverlayReader<T>? _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoCollectionAdapter{T}"/> class reading <typeparamref name="T"/> from the
    /// database it is stored in, which is the database of its named sink when it declares one.
    /// </summary>
    /// <param name="database">The default <see cref="IMongoDatabase"/> of the scope.</param>
    /// <param name="databases">The <see cref="IMongoDBReadModelDatabases"/> giving the database <typeparamref name="T"/> is stored in.</param>
    public MongoCollectionAdapter(IMongoDatabase database, IMongoDBReadModelDatabases databases)
        : this(databases.GetFor(typeof(T)))
    {
        // The default database is a parameter so the container prefers this constructor to the one-parameter one; the
        // databases give it back for every type that is not stored in a named sink.
        _ = database;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoCollectionAdapter{T}"/> class reading <typeparamref name="T"/> from the
    /// database it is stored in, through the read models of the rehearsal or branch the work runs in.
    /// </summary>
    /// <param name="database">The default <see cref="IMongoDatabase"/> of the scope.</param>
    /// <param name="databases">The <see cref="IMongoDBReadModelDatabases"/> giving the database <typeparamref name="T"/> is stored in.</param>
    /// <param name="overlays">The <see cref="IReadModelOverlays"/> giving the overlay of the current work.</param>
    /// <param name="tombstones">The <see cref="IMongoDBReadModelTombstones"/> giving what a rehearsal or branch removed.</param>
    /// <remarks>
    /// In a rehearsal or branch, finds, counts, aggregations (including LINQ queries) and distinct values read the
    /// rehearsal's or branch's documents on top of production's; see <see cref="MongoDBOverlayReader{T}"/>. Writes,
    /// change streams and the other operations always work on production's collection.
    /// </remarks>
    public MongoCollectionAdapter(IMongoDatabase database, IMongoDBReadModelDatabases databases, IReadModelOverlays overlays, IMongoDBReadModelTombstones tombstones)
        : this(database, databases)
    {
        _overlays = overlays;
        _tombstones = tombstones;
    }

    // The cursors are returned to the caller, which owns and disposes them.
#pragma warning disable CS0618, CS8625, SA1600, SA1127, CA2000
    public CollectionNamespace CollectionNamespace => _collection.CollectionNamespace;
    public IMongoDatabase Database => _collection.Database;
    public IBsonSerializer<T> DocumentSerializer => _collection.DocumentSerializer;
    public IMongoIndexManager<T> Indexes => _collection.Indexes;
    public MongoCollectionSettings Settings => _collection.Settings;
    public IMongoSearchIndexManager SearchIndexes => _collection.SearchIndexes;
    public IAsyncCursor<TResult> Aggregate<TResult>(PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Aggregate(null, pipeline, options, cancellationToken).GetAwaiter().GetResult() : _collection.Aggregate(pipeline, options, cancellationToken);
    public IAsyncCursor<TResult> Aggregate<TResult>(IClientSessionHandle session, PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Aggregate(session, pipeline, options, cancellationToken).GetAwaiter().GetResult() : _collection.Aggregate(session, pipeline, options, cancellationToken);
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateAsync(pipeline, options, cancellationToken);
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(IClientSessionHandle session, PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateAsync(session, pipeline, options, cancellationToken);
    public void AggregateToCollection<TResult>(PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateToCollection(pipeline, options, cancellationToken);
    public void AggregateToCollection<TResult>(IClientSessionHandle session, PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateToCollection(session, pipeline, options, cancellationToken);
    public Task AggregateToCollectionAsync<TResult>(PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateToCollectionAsync(pipeline, options, cancellationToken);
    public Task AggregateToCollectionAsync<TResult>(IClientSessionHandle session, PipelineDefinition<T, TResult> pipeline, AggregateOptions options = null, CancellationToken cancellationToken = default) => _collection.AggregateToCollectionAsync(session, pipeline, options, cancellationToken);
    public BulkWriteResult<T> BulkWrite(IEnumerable<WriteModel<T>> requests, BulkWriteOptions options = null, CancellationToken cancellationToken = default) => _collection.BulkWrite(requests, options, cancellationToken);
    public BulkWriteResult<T> BulkWrite(IClientSessionHandle session, IEnumerable<WriteModel<T>> requests, BulkWriteOptions options = null, CancellationToken cancellationToken = default) => _collection.BulkWrite(session, requests, options, cancellationToken);
    public Task<BulkWriteResult<T>> BulkWriteAsync(IEnumerable<WriteModel<T>> requests, BulkWriteOptions options = null, CancellationToken cancellationToken = default) => _collection.BulkWriteAsync(requests, options, cancellationToken);
    public Task<BulkWriteResult<T>> BulkWriteAsync(IClientSessionHandle session, IEnumerable<WriteModel<T>> requests, BulkWriteOptions options = null, CancellationToken cancellationToken = default) => _collection.BulkWriteAsync(session, requests, options, cancellationToken);
    public long Count(FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.Count(filter, options, cancellationToken);
    public long Count(IClientSessionHandle session, FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(session, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.Count(session, filter, options, cancellationToken);
    public Task<long> CountAsync(FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, filter, options, cancellationToken) : _collection.CountAsync(filter, options, cancellationToken);
    public Task<long> CountAsync(IClientSessionHandle session, FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(session, filter, options, cancellationToken) : _collection.CountAsync(session, filter, options, cancellationToken);
    public long CountDocuments(FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.CountDocuments(filter, options, cancellationToken);
    public long CountDocuments(IClientSessionHandle session, FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(session, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.CountDocuments(session, filter, options, cancellationToken);
    public Task<long> CountDocumentsAsync(FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, filter, options, cancellationToken) : _collection.CountDocumentsAsync(filter, options, cancellationToken);
    public Task<long> CountDocumentsAsync(IClientSessionHandle session, FilterDefinition<T> filter, CountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(session, filter, options, cancellationToken) : _collection.CountDocumentsAsync(session, filter, options, cancellationToken);
    public DeleteResult DeleteMany(FilterDefinition<T> filter, CancellationToken cancellationToken = default) => _collection.DeleteMany(filter, cancellationToken);
    public DeleteResult DeleteMany(FilterDefinition<T> filter, DeleteOptions options, CancellationToken cancellationToken = default) => _collection.DeleteMany(filter, options, cancellationToken);
    public DeleteResult DeleteMany(IClientSessionHandle session, FilterDefinition<T> filter, DeleteOptions options = null, CancellationToken cancellationToken = default) => _collection.DeleteMany(session, filter, options, cancellationToken);
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<T> filter, CancellationToken cancellationToken = default) => _collection.DeleteManyAsync(filter, cancellationToken);
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<T> filter, DeleteOptions options, CancellationToken cancellationToken = default) => _collection.DeleteManyAsync(filter, options, cancellationToken);
    public Task<DeleteResult> DeleteManyAsync(IClientSessionHandle session, FilterDefinition<T> filter, DeleteOptions options = null, CancellationToken cancellationToken = default) => _collection.DeleteManyAsync(session, filter, options, cancellationToken);
    public DeleteResult DeleteOne(FilterDefinition<T> filter, CancellationToken cancellationToken = default) => _collection.DeleteOne(filter, cancellationToken);
    public DeleteResult DeleteOne(FilterDefinition<T> filter, DeleteOptions options, CancellationToken cancellationToken = default) => _collection.DeleteOne(filter, options, cancellationToken);
    public DeleteResult DeleteOne(IClientSessionHandle session, FilterDefinition<T> filter, DeleteOptions options = null, CancellationToken cancellationToken = default) => _collection.DeleteOne(session, filter, options, cancellationToken);
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<T> filter, CancellationToken cancellationToken = default) => _collection.DeleteOneAsync(filter, cancellationToken);
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<T> filter, DeleteOptions options, CancellationToken cancellationToken = default) => _collection.DeleteOneAsync(filter, options, cancellationToken);
    public Task<DeleteResult> DeleteOneAsync(IClientSessionHandle session, FilterDefinition<T> filter, DeleteOptions options = null, CancellationToken cancellationToken = default) => _collection.DeleteOneAsync(session, filter, options, cancellationToken);
    public IAsyncCursor<TField> Distinct<TField>(FieldDefinition<T, TField> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Distinct(null, field, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.Distinct(field, filter, options, cancellationToken);
    public IAsyncCursor<TField> Distinct<TField>(IClientSessionHandle session, FieldDefinition<T, TField> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Distinct(session, field, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.Distinct(session, field, filter, options, cancellationToken);
    public Task<IAsyncCursor<TField>> DistinctAsync<TField>(FieldDefinition<T, TField> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Distinct(null, field, filter, options, cancellationToken) : _collection.DistinctAsync(field, filter, options, cancellationToken);
    public Task<IAsyncCursor<TField>> DistinctAsync<TField>(IClientSessionHandle session, FieldDefinition<T, TField> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Distinct(session, field, filter, options, cancellationToken) : _collection.DistinctAsync(session, field, filter, options, cancellationToken);
    public IAsyncCursor<TItem> DistinctMany<TItem>(FieldDefinition<T, IEnumerable<TItem>> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => _collection.DistinctMany(field, filter, options, cancellationToken);
    public IAsyncCursor<TItem> DistinctMany<TItem>(IClientSessionHandle session, FieldDefinition<T, IEnumerable<TItem>> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => _collection.DistinctMany(session, field, filter, options, cancellationToken);
    public Task<IAsyncCursor<TItem>> DistinctManyAsync<TItem>(FieldDefinition<T, IEnumerable<TItem>> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => _collection.DistinctManyAsync(field, filter, options, cancellationToken);
    public Task<IAsyncCursor<TItem>> DistinctManyAsync<TItem>(IClientSessionHandle session, FieldDefinition<T, IEnumerable<TItem>> field, FilterDefinition<T> filter, DistinctOptions options = null, CancellationToken cancellationToken = default) => _collection.DistinctManyAsync(session, field, filter, options, cancellationToken);
    public long EstimatedDocumentCount(EstimatedDocumentCountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, FilterDefinition<T>.Empty, null, cancellationToken).GetAwaiter().GetResult() : _collection.EstimatedDocumentCount(options, cancellationToken);
    public Task<long> EstimatedDocumentCountAsync(EstimatedDocumentCountOptions options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Count(null, FilterDefinition<T>.Empty, null, cancellationToken) : _collection.EstimatedDocumentCountAsync(options, cancellationToken);
    public Task<IAsyncCursor<TProjection>> FindAsync<TProjection>(FilterDefinition<T> filter, FindOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Find(null, filter, options, cancellationToken) : _collection.FindAsync(filter, options, cancellationToken);
    public Task<IAsyncCursor<TProjection>> FindAsync<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, FindOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Find(session, filter, options, cancellationToken) : _collection.FindAsync(session, filter, options, cancellationToken);
    public TProjection FindOneAndDelete<TProjection>(FilterDefinition<T> filter, FindOneAndDeleteOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndDelete(filter, options, cancellationToken);
    public TProjection FindOneAndDelete<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, FindOneAndDeleteOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndDelete(session, filter, options, cancellationToken);
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(FilterDefinition<T> filter, FindOneAndDeleteOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndDeleteAsync(filter, options, cancellationToken);
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, FindOneAndDeleteOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndDeleteAsync(session, filter, options, cancellationToken);
    public TProjection FindOneAndReplace<TProjection>(FilterDefinition<T> filter, T replacement, FindOneAndReplaceOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndReplace(filter, replacement, options, cancellationToken);
    public TProjection FindOneAndReplace<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, FindOneAndReplaceOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndReplace(session, filter, replacement, options, cancellationToken);
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(FilterDefinition<T> filter, T replacement, FindOneAndReplaceOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndReplaceAsync(filter, replacement, options, cancellationToken);
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, FindOneAndReplaceOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndReplaceAsync(session, filter, replacement, options, cancellationToken);
    public TProjection FindOneAndUpdate<TProjection>(FilterDefinition<T> filter, UpdateDefinition<T> update, FindOneAndUpdateOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndUpdate(filter, update, options, cancellationToken);
    public TProjection FindOneAndUpdate<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, FindOneAndUpdateOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndUpdate(session, filter, update, options, cancellationToken);
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(FilterDefinition<T> filter, UpdateDefinition<T> update, FindOneAndUpdateOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndUpdateAsync(filter, update, options, cancellationToken);
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, FindOneAndUpdateOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => _collection.FindOneAndUpdateAsync(session, filter, update, options, cancellationToken);
    public IAsyncCursor<TProjection> FindSync<TProjection>(FilterDefinition<T> filter, FindOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Find(null, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.FindSync(filter, options, cancellationToken);
    public IAsyncCursor<TProjection> FindSync<TProjection>(IClientSessionHandle session, FilterDefinition<T> filter, FindOptions<T, TProjection> options = null, CancellationToken cancellationToken = default) => Reader() is { } reader ? reader.Find(session, filter, options, cancellationToken).GetAwaiter().GetResult() : _collection.FindSync(session, filter, options, cancellationToken);
    public void InsertMany(IEnumerable<T> documents, InsertManyOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertMany(documents, options, cancellationToken);
    public void InsertMany(IClientSessionHandle session, IEnumerable<T> documents, InsertManyOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertMany(session, documents, options, cancellationToken);
    public Task InsertManyAsync(IEnumerable<T> documents, InsertManyOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertManyAsync(documents, options, cancellationToken);
    public Task InsertManyAsync(IClientSessionHandle session, IEnumerable<T> documents, InsertManyOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertManyAsync(session, documents, options, cancellationToken);
    public void InsertOne(T document, InsertOneOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertOne(document, options, cancellationToken);
    public void InsertOne(IClientSessionHandle session, T document, InsertOneOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertOne(session, document, options, cancellationToken);
    public Task InsertOneAsync(T document, CancellationToken _cancellationToken) => _collection.InsertOneAsync(document, _cancellationToken);
    public Task InsertOneAsync(T document, InsertOneOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertOneAsync(document, options, cancellationToken);
    public Task InsertOneAsync(IClientSessionHandle session, T document, InsertOneOptions options = null, CancellationToken cancellationToken = default) => _collection.InsertOneAsync(session, document, options, cancellationToken);
    public IAsyncCursor<TResult> MapReduce<TResult>(BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<T, TResult> options = null, CancellationToken cancellationToken = default) => _collection.MapReduce(map, reduce, options, cancellationToken);
    public IAsyncCursor<TResult> MapReduce<TResult>(IClientSessionHandle session, BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<T, TResult> options = null, CancellationToken cancellationToken = default) => _collection.MapReduce(session, map, reduce, options, cancellationToken);
    public Task<IAsyncCursor<TResult>> MapReduceAsync<TResult>(BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<T, TResult> options = null, CancellationToken cancellationToken = default) => _collection.MapReduceAsync(map, reduce, options, cancellationToken);
    public Task<IAsyncCursor<TResult>> MapReduceAsync<TResult>(IClientSessionHandle session, BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<T, TResult> options = null, CancellationToken cancellationToken = default) => _collection.MapReduceAsync(session, map, reduce, options, cancellationToken);
    public IFilteredMongoCollection<TDerivedDocument> OfType<TDerivedDocument>() where TDerivedDocument : T => _collection.OfType<TDerivedDocument>();
    public ReplaceOneResult ReplaceOne(FilterDefinition<T> filter, T replacement, ReplaceOptions options = null, CancellationToken cancellationToken = default) => _collection.ReplaceOne(filter, replacement, options, cancellationToken);
    public ReplaceOneResult ReplaceOne(FilterDefinition<T> filter, T replacement, UpdateOptions options, CancellationToken cancellationToken = default) => _collection.ReplaceOne(filter, replacement, options, cancellationToken);
    public ReplaceOneResult ReplaceOne(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, ReplaceOptions options = null, CancellationToken cancellationToken = default) => _collection.ReplaceOne(session, filter, replacement, options, cancellationToken);
    public ReplaceOneResult ReplaceOne(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, UpdateOptions options, CancellationToken cancellationToken = default) => _collection.ReplaceOne(session, filter, replacement, options, cancellationToken);
    public Task<ReplaceOneResult> ReplaceOneAsync(FilterDefinition<T> filter, T replacement, ReplaceOptions options = null, CancellationToken cancellationToken = default) => _collection.ReplaceOneAsync(filter, replacement, options, cancellationToken);
    public Task<ReplaceOneResult> ReplaceOneAsync(FilterDefinition<T> filter, T replacement, UpdateOptions options, CancellationToken cancellationToken = default) => _collection.ReplaceOneAsync(filter, replacement, options, cancellationToken);
    public Task<ReplaceOneResult> ReplaceOneAsync(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, ReplaceOptions options = null, CancellationToken cancellationToken = default) => _collection.ReplaceOneAsync(session, filter, replacement, options, cancellationToken);
    public Task<ReplaceOneResult> ReplaceOneAsync(IClientSessionHandle session, FilterDefinition<T> filter, T replacement, UpdateOptions options, CancellationToken cancellationToken = default) => _collection.ReplaceOneAsync(session, filter, replacement, options, cancellationToken);
    public UpdateResult UpdateMany(FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateMany(filter, update, options, cancellationToken);
    public UpdateResult UpdateMany(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateMany(session, filter, update, options, cancellationToken);
    public Task<UpdateResult> UpdateManyAsync(FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateManyAsync(filter, update, options, cancellationToken);
    public Task<UpdateResult> UpdateManyAsync(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateManyAsync(session, filter, update, options, cancellationToken);
    public UpdateResult UpdateOne(FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateOne(filter, update, options, cancellationToken);
    public UpdateResult UpdateOne(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateOne(session, filter, update, options, cancellationToken);
    public Task<UpdateResult> UpdateOneAsync(FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateOneAsync(filter, update, options, cancellationToken);
    public Task<UpdateResult> UpdateOneAsync(IClientSessionHandle session, FilterDefinition<T> filter, UpdateDefinition<T> update, UpdateOptions options = null, CancellationToken cancellationToken = default) => _collection.UpdateOneAsync(session, filter, update, options, cancellationToken);
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<T>, TResult> pipeline, ChangeStreamOptions options = null, CancellationToken cancellationToken = default) => _collection.Watch(pipeline, options, cancellationToken);
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<T>, TResult> pipeline, ChangeStreamOptions options = null, CancellationToken cancellationToken = default) => _collection.Watch(session, pipeline, options, cancellationToken);
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<T>, TResult> pipeline, ChangeStreamOptions options = null, CancellationToken cancellationToken = default) => _collection.WatchAsync(pipeline, options, cancellationToken);
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<T>, TResult> pipeline, ChangeStreamOptions options = null, CancellationToken cancellationToken = default) => _collection.WatchAsync(session, pipeline, options, cancellationToken);
    public IMongoCollection<T> WithReadConcern(ReadConcern readConcern) => _collection.WithReadConcern(readConcern);
    public IMongoCollection<T> WithReadPreference(ReadPreference readPreference) => _collection.WithReadPreference(readPreference);
    public IMongoCollection<T> WithWriteConcern(WriteConcern writeConcern) => _collection.WithWriteConcern(writeConcern);
#pragma warning restore CS0618, CS8625, SA1600, SA1127, CA2000

    MongoDBOverlayReader<T>? Reader()
    {
        var overlay = _overlays?.Current;
        if (overlay?.IsProduction != false || _tombstones is null)
        {
            return null;
        }

        var reader = _reader;
        if (reader?.Overlay.Equals(overlay) != true)
        {
            reader = _reader = new(_collection, overlay, _tombstones);
        }

        return reader;
    }
}
