// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the built-in <see cref="IDatabaseProvider"/> for PostgreSQL.
/// </summary>
internal sealed class PostgreSqlDatabaseProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public DatabaseType Type => DatabaseType.PostgreSql;

    /// <inheritdoc/>
    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder
        .UseNpgsql(connectionString, options => options.EnableRetryOnFailure())
        .ReplaceService<IMigrationsSqlGenerator, MigrationsSqlGeneratorForPostgreSQL>();

    /// <inheritdoc/>
    public IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, ILoggerFactory loggerFactory, IServiceBrokerManager serviceBrokerManager) =>
        new PostgreSqlChangeNotifier(connectionString, loggerFactory.CreateLogger<PostgreSqlChangeNotifier>());
}
