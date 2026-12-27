// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Defines everything Arc needs from one database provider: how to configure a <see cref="DbContext"/> for it, how to
/// observe changes in it and the SQL that differs between databases. Each provider package implements it;
/// <see cref="DatabaseProviders"/> is the seam they are resolved through.
/// </summary>
public interface IDatabaseProvider
{
    /// <summary>
    /// Gets the <see cref="DatabaseType"/> the provider serves.
    /// </summary>
    DatabaseType Type { get; }

    /// <summary>
    /// Gets the column types of the database.
    /// </summary>
    IDatabaseColumnTypes ColumnTypes { get; }

    /// <summary>
    /// Configures a <see cref="DbContextOptionsBuilder"/> for the provider, including its migrations SQL generator.
    /// </summary>
    /// <param name="builder">The <see cref="DbContextOptionsBuilder"/> to configure.</param>
    /// <param name="connectionString">The connection string to use.</param>
    /// <returns>The same builder, for chaining.</returns>
    DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString);

    /// <summary>
    /// Creates the <see cref="IDatabaseChangeNotifier"/> for the provider.
    /// </summary>
    /// <param name="connectionString">The connection string to observe.</param>
    /// <param name="services">The <see cref="IServiceProvider"/> to resolve what the notifier needs from.</param>
    /// <returns>The <see cref="IDatabaseChangeNotifier"/>.</returns>
    IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, IServiceProvider services);

    /// <summary>
    /// Checks whether a connection is one of the provider.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/>.</param>
    /// <returns>True if it is, false if not.</returns>
    bool Handles(DbConnection connection);

    /// <summary>
    /// Applies a <see cref="ResolvedConnection"/> over a connection string, onto a closed connection.
    /// </summary>
    /// <param name="connection">The <see cref="DbConnection"/> to apply to.</param>
    /// <param name="connectionString">The connection string the resolution applies over.</param>
    /// <param name="resolved">The <see cref="ResolvedConnection"/>.</param>
    void ApplyResolvedConnection(DbConnection connection, string connectionString, ResolvedConnection resolved);

    /// <summary>
    /// Checks whether an exception is the provider's authentication failure.
    /// </summary>
    /// <param name="exception">The <see cref="DbException"/>.</param>
    /// <returns>True if it is, false if not or if it is not an exception of the provider.</returns>
    bool IsAuthenticationFailure(DbException exception);

    /// <summary>
    /// Checks whether an exception is the provider's missing database or table.
    /// </summary>
    /// <param name="exception">The <see cref="DbException"/>.</param>
    /// <returns>True if it is, false if not or if it is not an exception of the provider.</returns>
    bool IsMissingDatabaseOrTable(DbException exception);

    /// <summary>
    /// Checks whether a property is an identity column that a single-statement upsert cannot insert into.
    /// </summary>
    /// <param name="property">The <see cref="IProperty"/>.</param>
    /// <returns>True if it is, false if not.</returns>
    bool IsIdentity(IProperty property);

    /// <summary>
    /// Gets the SQL for a single-statement upsert.
    /// </summary>
    /// <param name="statement">The <see cref="UpsertStatement"/>.</param>
    /// <returns>The SQL.</returns>
    string UpsertSql(UpsertStatement statement);

    /// <summary>
    /// Delimits an identifier.
    /// </summary>
    /// <param name="name">The identifier.</param>
    /// <returns>The delimited identifier.</returns>
    string DelimitIdentifier(string name);

    /// <summary>
    /// Gets the query for which of a set of tables exist.
    /// </summary>
    /// <param name="names">The comma-separated parameter list holding the table names.</param>
    /// <returns>The SQL.</returns>
    string TablesSql(string names);

    /// <summary>
    /// Gets the query for which of a set of tables have a column.
    /// </summary>
    /// <param name="column">The column name.</param>
    /// <param name="names">The comma-separated parameter list holding the table names.</param>
    /// <returns>The SQL.</returns>
    string TablesWithColumnSql(string column, string names);
}
