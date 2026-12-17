// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for SQL Server.
/// </summary>
internal sealed class SqlServerDatabaseProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.SqlServer;

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseSqlServer(connectionString, options => options.EnableRetryOnFailure())
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForSqlServer>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, ILoggerFactory loggerFactory, IServiceBrokerManager serviceBrokerManager) =>
        new SqlServerChangeNotifier(connectionString, serviceBrokerManager, loggerFactory.CreateLogger<SqlServerChangeNotifier>());
}
