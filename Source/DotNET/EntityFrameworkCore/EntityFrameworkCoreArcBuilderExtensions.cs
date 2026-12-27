// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Connections;
using Cratis.Arc.EntityFrameworkCore.Json;
using Cratis.Arc.Tenancy;
using Cratis.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Arc;

/// <summary>
/// Provides extension methods for <see cref="IArcBuilder"/> to configure Entity Framework Core.
/// </summary>
public static class EntityFrameworkCoreArcBuilderExtensions
{
    /// <summary>
    /// Default configuration section paths for <see cref="EntityFrameworkCoreOptions"/>.
    /// </summary>
    public static readonly string[] DefaultSectionPaths = ["Cratis", "EntityFrameworkCore"];

    /// <summary>
    /// Add Entity Framework Core support to the solution.
    /// </summary>
    /// <param name="arcBuilder"><see cref="IArcBuilder"/> to use Entity Framework Core with.</param>
    /// <param name="configureOptions">Optional callback for configuring <see cref="EntityFrameworkCoreOptions"/>.</param>
    /// <param name="configureEfCore">The optional callback for configuring <see cref="IEntityFrameworkCoreBuilder"/>.</param>
    /// <returns><see cref="IArcBuilder"/> for building continuation.</returns>
    /// <remarks>
    /// <see cref="EntityFrameworkCoreOptions"/> are bound from the <c>Cratis:EntityFrameworkCore</c> configuration section
    /// first; <paramref name="configureOptions"/> runs after and wins.
    /// </remarks>
    public static IArcBuilder WithEntityFrameworkCore(
        this IArcBuilder arcBuilder,
        Action<EntityFrameworkCoreOptions>? configureOptions = default,
        Action<IEntityFrameworkCoreBuilder>? configureEfCore = default)
    {
        // Add observation services first to ensure singleton registration takes precedence
        arcBuilder.Services.AddEntityFrameworkCoreObservation();

        var builder = new EntityFrameworkCoreBuilder(arcBuilder.Services, arcBuilder.Types);

        BindFromConfiguration(arcBuilder.Configuration.GetSection(ConfigurationPath.Combine(DefaultSectionPaths)), builder.Options);
        configureOptions?.Invoke(builder.Options);
        configureEfCore?.Invoke(builder);

        // Build and register JsonConversionOptions from the configured EF Core options so that
        // BaseDbContext (and direct callers) can resolve the final JsonSerializerOptions from DI.
        // The factory resolves IDerivedTypes from DI so that polymorphic types registered via
        // DerivedTypeJsonConverterFactory are handled correctly when model creation runs.
        var userConverters = builder.Options.JsonConverters.ToList();
        arcBuilder.Services.TryAddSingleton(sp =>
        {
            var derivedTypes = sp.GetService<IDerivedTypes>();
            var opts = new JsonConversionOptions(derivedTypes);
            foreach (var converter in userConverters)
            {
                opts.JsonSerializerOptions.Converters.Add(converter);
            }
            return opts;
        });

        AddConnectionResolution(arcBuilder.Services, builder.Options.ConnectionResolution);

        // The tombstones are read when a query runs, through the options the container holds.
        var tombstones = builder.Options.ReadModelTombstonesConnectionString;
        if (!string.IsNullOrWhiteSpace(tombstones))
        {
            arcBuilder.Services.Configure<EntityFrameworkCoreOptions>(options => options.ReadModelTombstonesConnectionString = tombstones);
        }

        // Auto-discover and register DbContext types if enabled
        if (builder.Options.AutoDiscoverDbContexts && !string.IsNullOrEmpty(builder.Options.ConnectionString))
        {
            builder.DiscoverAndRegisterDbContexts();
        }

        return arcBuilder;
    }

    static void BindFromConfiguration(IConfigurationSection section, EntityFrameworkCoreOptions options)
    {
        // Bound property by property: JsonConverters holds converter instances, which configuration cannot describe.
        options.ConnectionString = section.GetValue(nameof(EntityFrameworkCoreOptions.ConnectionString), options.ConnectionString);
        options.AutoDiscoverDbContexts = section.GetValue(nameof(EntityFrameworkCoreOptions.AutoDiscoverDbContexts), options.AutoDiscoverDbContexts);
        options.ReadModelTombstonesConnectionString = section.GetValue(nameof(EntityFrameworkCoreOptions.ReadModelTombstonesConnectionString), options.ReadModelTombstonesConnectionString) ?? string.Empty;
        var connectionResolution = section.GetSection(nameof(EntityFrameworkCoreOptions.ConnectionResolution));
        ConnectionResolutionOptionsValidation<EntityFrameworkCoreOptions>.EnsureValid(connectionResolution);
        connectionResolution.Bind(options.ConnectionResolution);
    }

    static void AddConnectionResolution(IServiceCollection services, ConnectionResolutionOptions options)
    {
        // Decided when the first context is configured, so the application-wide resolution configured in code through
        // ArcOptions applies as well as configuration does.
        services.AddConnectionResolution();

        // This integration owns the factory: an earlier self-binding must not bypass its configured resolver.
        services.Replace(ServiceDescriptor.Singleton(sp => new EntityFrameworkCoreConnectionResolution(
            sp.GetRequiredService<IConnectionResolvers>().For(options) is { } resolver
                ? new ConnectionResolutionInterceptor(resolver, sp.GetRequiredService<ITenantIdAccessor>())
                : null)));
    }
}
