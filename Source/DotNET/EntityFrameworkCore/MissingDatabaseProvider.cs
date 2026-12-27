// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Exception that is thrown when a database is used and no <see cref="IDatabaseProvider"/> is registered for it.
/// </summary>
/// <param name="type">The <see cref="DatabaseType"/> without a provider.</param>
/// <param name="dbContextType">The <see cref="Microsoft.EntityFrameworkCore.DbContext"/> type using the database, when known.</param>
public class MissingDatabaseProvider(DatabaseType type, Type? dbContextType = null) : Exception(MessageFor(type, dbContextType))
{
    static string MessageFor(DatabaseType type, Type? dbContextType)
    {
        var database = type switch
        {
            DatabaseType.Sqlite => "SQLite",
            DatabaseType.SqlServer => "SQL Server",
            DatabaseType.PostgreSql => "PostgreSQL",
            _ => type.ToString()
        };
        var problem = dbContextType is null
            ? $"No {database} provider is registered."
            : $"'{dbContextType.Name}' uses {database}, but no {database} provider is registered.";

        return $"{problem} Add the package Cratis.Arc.EntityFrameworkCore.{type}, in the same version as Cratis.Arc.EntityFrameworkCore, and call services.Add{type}DatabaseProvider().";
    }
}
