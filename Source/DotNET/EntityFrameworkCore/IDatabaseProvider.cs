// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Defines everything Arc needs from one database provider: how to configure a <see cref="DbContext"/> for it and how to
/// observe changes in it. The built-in providers (SQL Server, PostgreSQL and SQLite) implement it inside this package;
/// <see cref="DatabaseProviders"/> is the seam they are resolved through.
/// </summary>
public interface IDatabaseProvider
{
    /// <summary>
    /// Gets the <see cref="DatabaseType"/> the provider serves.
    /// </summary>
    DatabaseType Type { get; }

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
    /// <param name="loggerFactory">The <see cref="ILoggerFactory"/> to create loggers from.</param>
    /// <param name="serviceBrokerManager">The <see cref="IServiceBrokerManager"/> for providers that need one.</param>
    /// <returns>The <see cref="IDatabaseChangeNotifier"/>.</returns>
    IDatabaseChangeNotifier CreateChangeNotifier(string connectionString, ILoggerFactory loggerFactory, IServiceBrokerManager serviceBrokerManager);
}
