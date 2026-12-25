// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Extension methods for using PostgreSQL with Arc's Entity Framework Core support.
/// </summary>
public static class PostgreSqlServiceCollectionExtensions
{
    /// <summary>
    /// Adds PostgreSQL as a database Arc's Entity Framework Core support can use.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    /// <returns>The same <see cref="IServiceCollection"/>, for chaining.</returns>
    /// <remarks>
    /// Arc 25 already includes PostgreSQL, so this call changes nothing there. Arc 26 moves the PostgreSQL support into this
    /// package and requires the call.
    /// </remarks>
    public static IServiceCollection AddPostgreSqlDatabaseProvider(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
