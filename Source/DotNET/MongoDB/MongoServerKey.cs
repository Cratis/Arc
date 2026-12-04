// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Formats the server portion of a MongoDB deployment key.
/// </summary>
internal static class MongoServerKey
{
    /// <summary>
    /// Creates a key from server addresses, independent of the order in which they were supplied.
    /// </summary>
    /// <param name="servers">The servers in the deployment.</param>
    /// <returns>A key containing only hosts and ports.</returns>
    public static string Format(IEnumerable<MongoServerAddress> servers) =>
        string.Join(',', servers
            .Select(static server => string.Create(CultureInfo.InvariantCulture, $"{server.Host}:{server.Port}"))
            .Order(StringComparer.Ordinal));
}
