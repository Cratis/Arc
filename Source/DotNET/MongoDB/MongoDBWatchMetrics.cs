// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Instruments for shared MongoDB database change streams.
/// </summary>
internal static partial class MongoDBWatchMetrics
{
    /// <summary>Records a change received from the server.</summary>
    /// <param name="meter">The shared watch meter.</param>
    /// <param name="operation">The MongoDB operation type.</param>
    /// <param name="observed">Whether the change affects an Arc observation.</param>
    [Counter<int>("mongodb.watch.changes", "Changes delivered by a shared database change stream")]
    internal static partial void ChangeReceived(this IMeter<MongoDBWatcher> meter, string operation, bool observed);
}
