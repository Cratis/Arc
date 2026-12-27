// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for PostgreSQL.
/// </summary>
internal sealed class PostgreSqlDatabaseProvider : IDatabaseProvider
{
    /// <summary>
    /// PostgreSQL SQL states for failed authentication: invalid authorization specification and invalid password.
    /// </summary>
    public static readonly IReadOnlyCollection<string> PostgreSqlAuthenticationFailed = ["28000", "28P01"];

    const string PostgreSqlUnknownDatabase = "3D000";
    const string PostgreSqlUnknownTable = "42P01";

    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.PostgreSql;

    /// <inheritdoc/>
    public IDatabaseColumnTypes ColumnTypes { get; } = new PostgreSqlColumnTypes();

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseNpgsql(connectionString, options => options.EnableRetryOnFailure())
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForPostgreSQL>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, IServiceProvider services) =>
        new PostgreSqlChangeNotifier(connectionString, services.GetRequiredService<ILoggerFactory>().CreateLogger<PostgreSqlChangeNotifier>());

    /// <inheritdoc/>
    public bool Handles(DbConnection connection) => connection is NpgsqlConnection;

    /// <inheritdoc/>
    public void ApplyResolvedConnection(DbConnection connection, string connectionString, ResolvedConnection resolved)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (resolved.Database is not null)
        {
            builder.Database = resolved.Database;
        }

        if (resolved.Identity is { UserName: { } userName })
        {
            builder.Username = userName;
        }

        if ((resolved.Identity?.Password ?? resolved.Identity?.AccessToken) is { } password)
        {
            builder.Password = password;
        }

        connection.ConnectionString = builder.ConnectionString;
    }

    /// <inheritdoc/>
    public bool IsAuthenticationFailure(DbException exception) =>
        exception is PostgresException postgres && PostgreSqlAuthenticationFailed.Contains(postgres.SqlState);

    /// <inheritdoc/>
    public bool IsMissingDatabaseOrTable(DbException exception) =>
        exception is PostgresException postgres &&
        (string.Equals(postgres.SqlState, PostgreSqlUnknownDatabase, StringComparison.Ordinal) ||
         string.Equals(postgres.SqlState, PostgreSqlUnknownTable, StringComparison.Ordinal));

    /// <inheritdoc/>
    public bool IsIdentity(IProperty property) => false;

    /// <inheritdoc/>
    public string UpsertSql(UpsertStatement statement) => statement.ToOnConflictSql();

    /// <inheritdoc/>
    public string DelimitIdentifier(string name) => $"\"{name}\"";

    /// <inheritdoc/>
    public string TablesSql(string names) => $"SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ({names})";

    /// <inheritdoc/>
    public string TablesWithColumnSql(string column, string names) =>
        $"SELECT TABLE_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE COLUMN_NAME = '{column}' AND TABLE_NAME IN ({names})";
}
