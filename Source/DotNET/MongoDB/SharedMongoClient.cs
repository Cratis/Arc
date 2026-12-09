// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Forwards native client operations without transferring ownership of the factory's shared root client.
/// </summary>
/// <param name="client">The process-shared native client.</param>
internal sealed class SharedMongoClient(IMongoClient client) : MongoClientHandle(client, dispose: null);
