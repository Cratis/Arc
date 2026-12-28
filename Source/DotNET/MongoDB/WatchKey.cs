// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Identifies one shared change stream: a database on a deployment, as reached with a set of connection settings.
/// </summary>
/// <param name="Identity">The <see cref="MongoClientIdentity"/> of the deployment and how it is reached.</param>
/// <param name="Cluster">The driver cluster whose connections the stream uses.</param>
/// <param name="Database">The name of the database.</param>
/// <remarks>
/// Two client instances on one cluster - an intercepted client and the driver client behind it, for instance - share one
/// stream, while the same database name on two deployments (different TLS, replica set or credentials) does not. Neither do
/// two clients with equal settings and a cluster each: a stream stops working when its cluster closes, and closing one
/// client must not stop observations on the other. Two hosts in one process that use the same database are such clients.
/// </remarks>
readonly record struct WatchKey(MongoClientIdentity Identity, ClusterId? Cluster, string Database)
{
    /// <summary>
    /// Creates the key for a database on a client.
    /// </summary>
    /// <param name="client">The <see cref="IMongoClient"/> the database is reached with.</param>
    /// <param name="database">The name of the database.</param>
    /// <returns>The <see cref="WatchKey"/>.</returns>
    public static WatchKey For(IMongoClient client, string database) => new(MongoClientIdentity.From(client.Settings), client.Cluster?.ClusterId, database);
}
