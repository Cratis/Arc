// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for SQL Server.
/// </summary>
internal sealed class SqlServerDatabaseProvider : IDatabaseProvider
{
    /// <summary>
    /// SQL Server error number for a failed login.
    /// </summary>
    public const int SqlServerLoginFailed = 18456;

    const int SqlServerCannotOpenDatabase = 4060;
    const int SqlServerUnknownObject = 208;

    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.SqlServer;

    /// <inheritdoc/>
    public IDatabaseColumnTypes ColumnTypes { get; } = new SqlServerColumnTypes();

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseSqlServer(connectionString, options => options.EnableRetryOnFailure())
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForSqlServer>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, IServiceProvider services)
    {
        var loggerFactory = services.GetRequiredService<ILoggerFactory>();
        var serviceBrokerManager = services.GetService<IServiceBrokerManager>()
            ?? new ServiceBrokerManager(loggerFactory.CreateLogger<ServiceBrokerManager>());

        return new SqlServerChangeNotifier(connectionString, serviceBrokerManager, loggerFactory.CreateLogger<SqlServerChangeNotifier>());
    }

    /// <inheritdoc/>
    public bool Handles(DbConnection connection) => connection is SqlConnection;

    /// <inheritdoc/>
    public void ApplyResolvedConnection(DbConnection connection, string connectionString, ResolvedConnection resolved)
    {
        var sql = (SqlConnection)connection;
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (resolved.Database is not null)
        {
            builder.InitialCatalog = resolved.Database;
        }

        if (resolved.Identity is { UserName: { } userName })
        {
            builder.UserID = userName;
        }

        if (resolved.Identity is { Password: { } password })
        {
            builder.Password = password;
        }

        // The access token must be cleared before the connection string changes, and set after: SQL Server refuses an
        // access token next to a password or integrated security, in either order of assignment.
        sql.AccessToken = null;
        sql.ConnectionString = builder.ConnectionString;
        sql.AccessToken = resolved.Identity?.AccessToken;
    }

    /// <inheritdoc/>
    public bool IsAuthenticationFailure(DbException exception) =>
        exception is SqlException sql && sql.Errors.Cast<SqlError>().Any(_ => _.Number == SqlServerLoginFailed);

    /// <inheritdoc/>
    public bool IsMissingDatabaseOrTable(DbException exception) =>
        exception is SqlException sql && sql.Errors.Cast<SqlError>().Any(_ => _.Number is SqlServerCannotOpenDatabase or SqlServerUnknownObject);

    /// <inheritdoc/>
    public bool IsIdentity(IProperty property) =>
        SqlServerPropertyExtensions.GetValueGenerationStrategy(property) == SqlServerValueGenerationStrategy.IdentityColumn;

    /// <inheritdoc/>
    public string UpsertSql(UpsertStatement statement)
    {
        var match = string.Join(" AND ", statement.Keys.Select(_ => $"target.{_} = source.{_}"));
        var update = statement.Updates.Count == 0
            ? string.Empty
            : $" WHEN MATCHED THEN UPDATE SET {string.Join(", ", statement.Updates.Select(_ => $"target.{_} = source.{_}"))}";
        return $"MERGE INTO {statement.Table} WITH (HOLDLOCK) AS target USING (VALUES ({string.Join(", ", statement.Parameters)})) AS source ({string.Join(", ", statement.Columns)}) ON {match}{update} WHEN NOT MATCHED THEN INSERT ({string.Join(", ", statement.Columns)}) VALUES ({string.Join(", ", statement.Columns.Select(_ => $"source.{_}"))});";
    }

    /// <inheritdoc/>
    public string DelimitIdentifier(string name) => $"[{name}]";

    /// <inheritdoc/>
    public string TablesSql(string names) => $"SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ({names})";

    /// <inheritdoc/>
    public string TablesWithColumnSql(string column, string names) =>
        $"SELECT TABLE_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE COLUMN_NAME = '{column}' AND TABLE_NAME IN ({names})";
}
