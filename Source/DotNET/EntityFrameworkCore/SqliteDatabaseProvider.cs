// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for SQLite.
/// </summary>
internal sealed class SqliteDatabaseProvider : IDatabaseProvider
{
    const int SqliteError = 1;

    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.Sqlite;

    /// <inheritdoc/>
    public IDatabaseColumnTypes ColumnTypes { get; } = new SqliteColumnTypes();

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseSqlite(connectionString)
        .EnsurePathsExist(connectionString)
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForSqlite>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, IServiceProvider services) =>
        new SqliteChangeNotifier(services.GetRequiredService<ILoggerFactory>().CreateLogger<SqliteChangeNotifier>());

    /// <inheritdoc/>
    public bool Handles(DbConnection connection) => connection is SqliteConnection;

    /// <inheritdoc/>
    public void ApplyResolvedConnection(DbConnection connection, string connectionString, ResolvedConnection resolved)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (resolved.Database is not null)
        {
            builder.DataSource = resolved.Database;
        }

        connection.ConnectionString = builder.ConnectionString;
    }

    /// <inheritdoc/>
    public bool IsAuthenticationFailure(DbException exception) => false;

    /// <inheritdoc/>
    public bool IsMissingDatabaseOrTable(DbException exception) =>
        exception is SqliteException sqlite && sqlite.SqliteErrorCode == SqliteError && sqlite.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsIdentity(IProperty property) => false;

    /// <inheritdoc/>
    public string UpsertSql(UpsertStatement statement) => statement.ToOnConflictSql();

    /// <inheritdoc/>
    public string DelimitIdentifier(string name) => $"\"{name}\"";

    /// <inheritdoc/>
    public string TablesSql(string names) => $"SELECT name FROM sqlite_master WHERE type = 'table' AND name IN ({names})";

    /// <inheritdoc/>
    public string TablesWithColumnSql(string column, string names) =>
        $"SELECT m.name FROM sqlite_master AS m JOIN pragma_table_info(m.name) AS c WHERE m.type = 'table' AND c.name = '{column}' AND m.name IN ({names})";
}
