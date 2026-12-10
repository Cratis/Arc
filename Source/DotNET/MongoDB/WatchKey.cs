// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Identifies one shared change stream: a database on a deployment, as reached with a set of connection settings.
/// </summary>
/// <param name="Identity">The <see cref="MongoClientIdentity"/> of the deployment and how it is reached.</param>
/// <param name="Database">The name of the database.</param>
/// <remarks>
/// Keyed by the same identity <see cref="MongoDBClientFactory"/> caches clients on, so the same deployment reached through
/// two client instances - an intercepted client and the driver client behind it, for instance - shares one stream, while
/// the same database name on two deployments (different TLS, replica set or credentials) does not.
/// </remarks>
readonly record struct WatchKey(MongoClientIdentity Identity, string Database)
{
    /// <summary>
    /// Creates the key for a database on a client.
    /// </summary>
    /// <param name="client">The <see cref="IMongoClient"/> the database is reached with.</param>
    /// <param name="database">The name of the database.</param>
    /// <returns>The <see cref="WatchKey"/>.</returns>
    public static WatchKey For(IMongoClient client, string database) => new(MongoClientIdentity.From(client.Settings), database);
}
