// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Extension methods for using SQL Server with Arc's Entity Framework Core support.
/// </summary>
public static class SqlServerDatabaseProviderExtensions
{
    /// <summary>
    /// Adds SQL Server as a database Arc's Entity Framework Core support can use.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    /// <returns>The same <see cref="IServiceCollection"/>, for chaining.</returns>
    /// <remarks>
    /// Required for every application that uses SQL Server. The provider is registered for the whole process, and
    /// repeating the call is safe.
    /// </remarks>
    public static IServiceCollection AddSqlServerDatabaseProvider(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        DatabaseProviders.Register(new SqlServerDatabaseProvider());

        // Use Replace to ensure singleton lifetime; AddBindingsByConvention() may have registered it already.
        services.Replace(ServiceDescriptor.Singleton<IServiceBrokerManager, ServiceBrokerManager>());
        return services;
    }
}
