// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data.Common;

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
    /// Gets all registered providers.
    /// </summary>
    internal static IReadOnlyCollection<IDatabaseProvider> All => [.. _providers.Values];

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
    /// <exception cref="UnsupportedDatabaseType">Thrown when the type is <see cref="DatabaseType.Unknown"/>.</exception>
    /// <exception cref="MissingDatabaseProvider">Thrown when no provider is registered for the type.</exception>
    public static IDatabaseProvider For(DatabaseType type)
    {
        if (_providers.TryGetValue(type, out var provider))
        {
            return provider;
        }

        throw type == DatabaseType.Unknown ? new UnsupportedDatabaseType() : new MissingDatabaseProvider(type);
    }

    /// <summary>
    /// Gets the provider for a connection. A connection no provider recognizes is treated as SQLite when SQLite is
    /// registered, which is what makes wrapped SQLite connections work.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/>.</param>
    /// <returns>The registered <see cref="IDatabaseProvider"/>.</returns>
    /// <exception cref="UnsupportedDatabaseType">Thrown when no registered provider can serve the connection.</exception>
    internal static IDatabaseProvider For(DbConnection connection) =>
        All.FirstOrDefault(_ => _.Handles(connection))
        ?? (_providers.TryGetValue(DatabaseType.Sqlite, out var sqlite) ? sqlite : throw new UnsupportedDatabaseType());

    /// <summary>
    /// Gets the provider for an Entity Framework Core provider name.
    /// </summary>
    /// <param name="providerName">The provider name.</param>
    /// <returns>The registered <see cref="IDatabaseProvider"/>, or <see langword="null"/> when Arc does not support the database.</returns>
    /// <exception cref="MissingDatabaseProvider">Thrown when the database is supported and no provider is registered for it.</exception>
    internal static IDatabaseProvider? ForProviderName(string? providerName) =>
        providerName.TryGetDatabaseTypeFromProvider(out var type) ? For(type) : null;

    /// <summary>
    /// Checks whether the model converts a <see cref="Guid"/> property to text for a <see cref="DatabaseType"/>.
    /// </summary>
    /// <param name="type">The <see cref="DatabaseType"/>.</param>
    /// <returns>True if it does, false if not.</returns>
    /// <exception cref="MissingDatabaseProvider">Thrown when no provider is registered for the type.</exception>
    internal static bool StoresGuidAsText(DatabaseType type) => type != DatabaseType.Unknown && For(type).ColumnTypes.StoresGuidAsText;
}
