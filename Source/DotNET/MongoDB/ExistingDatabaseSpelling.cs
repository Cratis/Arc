// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Finds the spelling a MongoDB database already has, whatever casing it is asked for in.
/// </summary>
/// <remarks>
/// MongoDB database names are unique without regard to casing, and a second spelling of an existing database is refused.
/// Another writer, such as Chronicle for a namespace created as <c>Hive-Consulting</c>, may have created the database
/// under a different casing than the one a tenant id gives, so the spelling that exists is the one that is opened.
/// A database that does not exist yet keeps the requested spelling and is looked for again after a short while.
/// </remarks>
/// <param name="timeProvider">The <see cref="TimeProvider"/> telling when a missing database is looked for again.</param>
internal sealed class ExistingDatabaseSpelling(TimeProvider timeProvider)
{
    static readonly TimeSpan _missingRecheckInterval = TimeSpan.FromSeconds(10);

    readonly ConcurrentDictionary<(IMongoClient Client, string Name), string> _found = new(new ClientAndNameComparer());
    readonly ConcurrentDictionary<(IMongoClient Client, string Name), DateTimeOffset> _missing = new(new ClientAndNameComparer());

    /// <summary>
    /// Gets the spelling the database has.
    /// </summary>
    /// <param name="client">The <see cref="IMongoClient"/> the database lives on.</param>
    /// <param name="name">The name of the database, in any casing.</param>
    /// <returns>The name as the database is spelled, or <paramref name="name"/> when it does not exist yet.</returns>
    public string For(IMongoClient client, string name)
    {
        var key = (client, name);
        if (_found.TryGetValue(key, out var known))
        {
            return known;
        }

        var now = timeProvider.GetUtcNow();
        if (_missing.TryGetValue(key, out var lookedAt) && now - lookedAt < _missingRecheckInterval)
        {
            return name;
        }

        string? existing;
        try
        {
            using var cursor = client.ListDatabaseNames(CancellationToken.None);
            existing = null;
            while (cursor.MoveNext())
            {
                existing = cursor.Current.FirstOrDefault(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    break;
                }
            }
        }
        catch (MongoException)
        {
            // Without the right to list databases, or without a server to ask, the name is used as given.
            return name;
        }

        if (existing is null)
        {
            _missing[key] = now;
            return name;
        }

        _found[key] = existing;
        _missing.TryRemove(key, out _);
        return existing;
    }

    sealed class ClientAndNameComparer : IEqualityComparer<(IMongoClient Client, string Name)>
    {
        public bool Equals((IMongoClient Client, string Name) x, (IMongoClient Client, string Name) y) =>
            ReferenceEquals(x.Client, y.Client) && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((IMongoClient Client, string Name) obj) =>
            HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Client), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name));
    }
}
