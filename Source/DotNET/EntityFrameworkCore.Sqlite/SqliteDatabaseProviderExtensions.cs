// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Extension methods for using SQLite with Arc's Entity Framework Core support.
/// </summary>
public static class SqliteDatabaseProviderExtensions
{
    /// <summary>
    /// Adds SQLite as a database Arc's Entity Framework Core support can use.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    /// <returns>The same <see cref="IServiceCollection"/>, for chaining.</returns>
    /// <remarks>
    /// Required for every application that uses SQLite. The provider is registered for the whole process, and
    /// repeating the call is safe.
    /// </remarks>
    public static IServiceCollection AddSqliteDatabaseProvider(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        DatabaseProviders.Register(new SqliteDatabaseProvider());
        return services;
    }
}
