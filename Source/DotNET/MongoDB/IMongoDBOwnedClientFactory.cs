// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Creates MongoDB clients whose lifetime is controlled by the caller.
/// </summary>
public interface IMongoDBOwnedClientFactory
{
    /// <summary>
    /// Creates an uncached MongoDB client that the caller must dispose.
    /// </summary>
    /// <param name="settings">The settings for the client.</param>
    /// <returns>A new <see cref="IMongoClient"/> owned by the caller.</returns>
    IMongoClient CreateOwned(MongoClientSettings settings);
}
