// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Instruments for shared MongoDB database change streams.
/// </summary>
internal static partial class MongoDBWatchMetrics
{
    /// <summary>Records a shared stream change and whether an observation tracks it.</summary>
    /// <param name="meter">The shared watch meter.</param>
    /// <param name="change">The change delivered by the server.</param>
    /// <param name="observed">The namespaces currently watched by observations.</param>
    internal static void RecordChange(this IMeter<MongoDBWatcher> meter, ChangeStreamDocument<BsonDocument> change, IReadOnlyDictionary<CollectionNamespace, int> observed) =>
        meter.ChangeReceived(change.OperationType.ToString(), IsObserved(change, observed));

    /// <summary>Records a change received from the server.</summary>
    /// <param name="meter">The shared watch meter.</param>
    /// <param name="operation">The MongoDB operation type.</param>
    /// <param name="observed">Whether the change affects an Arc observation.</param>
    [Counter<int>("mongodb.watch.changes", "Changes delivered by a shared database change stream")]
    internal static partial void ChangeReceived(this IMeter<MongoDBWatcher> meter, string operation, bool observed);

    static bool IsObserved(ChangeStreamDocument<BsonDocument> change, IReadOnlyDictionary<CollectionNamespace, int> observed) =>
        change.OperationType is ChangeStreamOperationType.Invalidate or ChangeStreamOperationType.DropDatabase ||
        (change.CollectionNamespace is not null && observed.ContainsKey(change.CollectionNamespace)) ||
        (change.OperationType == ChangeStreamOperationType.Rename && change.RenameTo is not null && observed.ContainsKey(change.RenameTo));
}
