// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for SQLite.
/// </summary>
internal sealed class SqliteDatabaseProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.Sqlite;

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseSqlite(connectionString)
        .EnsurePathsExist(connectionString)
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForSqlite>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, ILoggerFactory loggerFactory, IServiceBrokerManager serviceBrokerManager) =>
        new SqliteChangeNotifier(loggerFactory.CreateLogger<SqliteChangeNotifier>());
}
