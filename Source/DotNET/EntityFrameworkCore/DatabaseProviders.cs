// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the registry of <see cref="IDatabaseProvider"/> instances, keyed by <see cref="DatabaseType"/>. The three built-in
/// providers are registered by default; <see cref="Register"/> replaces or adds one, which is how a provider-specific package
/// opts in once the built-in ones no longer ship in this package.
/// </summary>
public static class DatabaseProviders
{
    static readonly ConcurrentDictionary<DatabaseType, IDatabaseProvider> _providers = new(
        new IDatabaseProvider[]
        {
            new SqliteDatabaseProvider(),
            new SqlServerDatabaseProvider(),
            new PostgreSqlDatabaseProvider()
        }.ToDictionary(_ => _.Type));

    /// <summary>
    /// Registers a provider for its <see cref="IDatabaseProvider.Type"/>, replacing any earlier one.
    /// </summary>
    /// <param name="provider">The <see cref="IDatabaseProvider"/> to register.</param>
    public static void Register(IDatabaseProvider provider) => _providers[provider.Type] = provider;

    /// <summary>
    /// Gets the provider for a <see cref="DatabaseType"/>.
    /// </summary>
    /// <param name="type">The <see cref="DatabaseType"/>.</param>
    /// <returns>The registered <see cref="IDatabaseProvider"/>.</returns>
    /// <exception cref="UnsupportedDatabaseType">Thrown when no provider is registered for the type.</exception>
    public static IDatabaseProvider For(DatabaseType type) =>
        _providers.TryGetValue(type, out var provider) ? provider : throw new UnsupportedDatabaseType();
}
