// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data.Common;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the registry of <see cref="IDatabaseProvider"/> instances, keyed by <see cref="DatabaseType"/>. It starts empty;
/// each provider package registers its own through <see cref="Register"/>.
/// </summary>
public static class DatabaseProviders
{
    /// <summary>
    /// The connection types of the drivers, named as text because this package references none of them.
    /// </summary>
    static readonly (string Connection, DatabaseType Type)[] _driverConnections =
    [
        ("Microsoft.Data.SqlClient.SqlConnection", DatabaseType.SqlServer),
        ("Npgsql.NpgsqlConnection", DatabaseType.PostgreSql),
        ("Microsoft.Data.Sqlite.SqliteConnection", DatabaseType.Sqlite)
    ];

    static readonly string[] _driverServerExceptions = ["Microsoft.Data.SqlClient.SqlException", "Npgsql.PostgresException"];

    static readonly ConcurrentDictionary<DatabaseType, IDatabaseProvider> _providers = new();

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
    /// Gets the provider for a connection. A connection of an unknown type is treated as SQLite when SQLite is
    /// registered, which is what makes wrapped SQLite connections work.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/>.</param>
    /// <returns>The registered <see cref="IDatabaseProvider"/>.</returns>
    /// <exception cref="MissingDatabaseProvider">Thrown for a SQL Server, PostgreSQL or SQLite connection without its provider.</exception>
    /// <exception cref="UnsupportedDatabaseType">Thrown when no registered provider can serve the connection.</exception>
    internal static IDatabaseProvider For(DbConnection connection) =>
        Handling(connection)
        ?? (_providers.TryGetValue(DatabaseType.Sqlite, out var sqlite) ? sqlite : throw new UnsupportedDatabaseType());

    /// <summary>
    /// Gets the registered provider that recognizes a connection.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/>.</param>
    /// <returns>The <see cref="IDatabaseProvider"/>, or <see langword="null"/> for a connection of an unknown type.</returns>
    /// <exception cref="MissingDatabaseProvider">Thrown for a SQL Server, PostgreSQL or SQLite connection without its provider.</exception>
    internal static IDatabaseProvider? Handling(DbConnection connection)
    {
        if (All.FirstOrDefault(_ => _.Handles(connection)) is { } provider)
        {
            return provider;
        }

        foreach (var (typeName, type) in _driverConnections)
        {
            if (IsOrDerivesFrom(connection.GetType(), typeName))
            {
                throw new MissingDatabaseProvider(type);
            }
        }

        return null;
    }

    /// <summary>
    /// Checks whether an exception is an error reported by a SQL Server or PostgreSQL server.
    /// </summary>
    /// <param name="exception">The <see cref="DbException"/>.</param>
    /// <returns>True if it is, false if not.</returns>
    internal static bool IsDriverServerException(DbException exception) =>
        _driverServerExceptions.Any(_ => IsOrDerivesFrom(exception.GetType(), _));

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

    static bool IsOrDerivesFrom(Type? type, string fullName)
    {
        while (type is not null && !string.Equals(type.FullName, fullName, StringComparison.Ordinal))
        {
            type = type.BaseType;
        }

        return type is not null;
    }
}
