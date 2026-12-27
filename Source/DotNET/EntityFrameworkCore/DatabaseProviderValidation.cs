// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the check at host start that every context added with a connection string has a database provider.
/// </summary>
/// <param name="registrations">The contexts added with a connection string.</param>
/// <remarks>
/// Checking when the host starts, rather than when a context is added, makes the order of the registration calls irrelevant.
/// </remarks>
internal sealed class DatabaseProviderValidation(IEnumerable<DatabaseContextRegistration> registrations) : IHostedLifecycleService
{
    /// <summary>
    /// Records a context added with a connection string and adds the check.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    /// <param name="dbContextType">The type of the context.</param>
    /// <param name="connectionString">The connection string it was added with.</param>
    public static void Add(IServiceCollection services, Type dbContextType, string connectionString)
    {
        services.AddSingleton(new DatabaseContextRegistration(dbContextType, connectionString));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, DatabaseProviderValidation>());
    }

    /// <inheritdoc/>
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        foreach (var registration in registrations)
        {
            Validate(registration);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    static void Validate(DatabaseContextRegistration registration)
    {
        // An empty or unrecognized connection string fails when the context is first used.
        if (string.IsNullOrEmpty(registration.ConnectionString))
        {
            return;
        }

        DatabaseType type;
        try
        {
            type = registration.ConnectionString.GetDatabaseType();
        }
        catch (UnsupportedDatabaseType)
        {
            return;
        }

        try
        {
            DatabaseProviders.For(type);
        }
        catch (MissingDatabaseProvider)
        {
            throw new MissingDatabaseProvider(type, registration.DbContextType);
        }
    }
}
