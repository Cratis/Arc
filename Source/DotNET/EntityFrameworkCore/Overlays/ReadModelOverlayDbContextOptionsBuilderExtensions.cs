// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Extension methods for reading the read models of a rehearsal or branch on top of production's.
/// </summary>
public static class ReadModelOverlayDbContextOptionsBuilderExtensions
{
    /// <summary>
    /// Register the services queries in a rehearsal or branch read through.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddReadModelOverlays(this IServiceCollection services)
    {
        services.AddOptions<EntityFrameworkCoreOptions>();
        services.TryAddSingleton<IEntityFrameworkCoreReadModelTombstones, ChronicleEntityFrameworkCoreReadModelTombstones>();
        return services;
    }

    /// <summary>
    /// Make queries in a rehearsal or branch read the rehearsal's or branch's rows on top of production's, when the
    /// application has rehearsals.
    /// </summary>
    /// <param name="options">The <see cref="DbContextOptionsBuilder"/>.</param>
    /// <param name="serviceProvider">The application's <see cref="IServiceProvider"/>.</param>
    /// <returns>The <see cref="DbContextOptionsBuilder"/> for continuation.</returns>
    public static DbContextOptionsBuilder AddReadModelOverlays(this DbContextOptionsBuilder options, IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService<IReadModelOverlays>() is { } overlays &&
            serviceProvider.GetService<IEntityFrameworkCoreReadModelTombstones>() is { } tombstones)
        {
            options.AddInterceptors(new ReadModelOverlayInterceptor(overlays, tombstones));
        }

        return options;
    }
}
