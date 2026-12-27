// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Connections;

namespace Cratis.Arc.EntityFrameworkCore.Connections;

/// <summary>
/// Provides extension methods for applying a <see cref="ResolvedConnection"/> to a <see cref="DbConnection"/>.
/// </summary>
public static class ResolvedConnectionDbConnectionExtensions
{
    /// <summary>
    /// Get the storage kind of a connection, one of <see cref="WellKnownConnectionStorage"/>.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/>.</param>
    /// <returns>The storage kind.</returns>
    /// <exception cref="MissingDatabaseProvider">Thrown for a SQL Server, PostgreSQL or SQLite connection without its database provider.</exception>
    /// <exception cref="UnsupportedDatabaseType">Thrown when no registered database provider handles the connection.</exception>
    public static string GetConnectionStorage(this DbConnection connection) =>
        DatabaseProviders.Handling(connection)?.Type switch
        {
            DatabaseType.SqlServer => WellKnownConnectionStorage.SqlServer,
            DatabaseType.PostgreSql => WellKnownConnectionStorage.PostgreSql,
            DatabaseType.Sqlite => WellKnownConnectionStorage.Sqlite,
            _ => throw new UnsupportedDatabaseType()
        };

    /// <summary>
    /// Apply a <see cref="ResolvedConnection"/> over a configured connection string, onto a closed connection.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/> to apply to. It must not be open.</param>
    /// <param name="configured">The configured connection string the resolution applies over.</param>
    /// <param name="resolved">The <see cref="ResolvedConnection"/>.</param>
    /// <remarks>
    /// <list type="bullet">
    /// <item>A resolved connection string replaces the configured one.</item>
    /// <item>A resolved database replaces the database of the connection string — the file for SQLite.</item>
    /// <item>A user name and password replace those of the connection string. SQLite has no identity, so it is ignored.</item>
    /// <item>An access token is set as the access token of the connection for SQL Server and as the password for PostgreSQL.</item>
    /// <item>A connection of an unknown type is treated as SQLite when the SQLite provider is registered.</item>
    /// </list>
    /// </remarks>
    public static void ApplyResolvedConnection(this DbConnection connection, string configured, ResolvedConnection resolved)
    {
        var connectionString = string.IsNullOrEmpty(resolved.ConnectionString) ? configured : resolved.ConnectionString;
        DatabaseProviders.For(connection).ApplyResolvedConnection(connection, connectionString, resolved);
    }
}
