// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Arc;
using Cratis.Arc.MongoDB;
using Cratis.Arc.MongoDB.Overlays;
using Cratis.Arc.MongoDB.Sinks;
using Cratis.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Provides extension methods for <see cref="IServiceCollection"/> for configuring MongoDB.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Default configuration section paths for Arc options.
    /// </summary>
    public static readonly string[] DefaultSectionPaths = ["Cratis", "MongoDB"];

    /// <summary>
    /// Add MongoDB to the solution. Configures default settings for the MongoDB Driver.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to use MongoDB with.</param>
    /// <param name="configureOptions">Optional callback for configuring <see cref="MongoDBOptions"/>.</param>
    /// <param name="configureMongoDB">The optional callback for configuring <see cref="IMongoDBBuilder"/>.</param>
    /// <param name="mongoDBConfigSectionPath">Optional string for the <see cref="MongoDBOptions"/> config section path.</param>
    /// <returns><see cref="IServiceCollection"/> for building continuation.</returns>
    public static IServiceCollection AddCratisMongoDB(
        this IServiceCollection services,
        Action<MongoDBOptions>? configureOptions = default,
        Action<IMongoDBBuilder>? configureMongoDB = default,
        string? mongoDBConfigSectionPath = null)
    {
        var mongoDBBuilder = CreateMongoDBBuilder(configureMongoDB);

        ConfigureNamingPolicy(services, mongoDBBuilder);
        MongoDBDefaults.Initialize(mongoDBBuilder);
        AddServices(
            services,
            mongoDBBuilder,
            mongoDBConfigSectionPath ?? ConfigurationPath.Combine(DefaultSectionPaths),
            configureOptions);
        return services;
    }

    /// <summary>
    /// Adds the process-wide <see cref="IMongoDBWatcher"/> that observable MongoDB queries share their change streams
    /// through, without the rest of the MongoDB configuration.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add the watcher to.</param>
    /// <returns><see cref="IServiceCollection"/> for building continuation.</returns>
    /// <remarks>
    /// For a library that brings its own <see cref="IMongoDatabase"/> and observes its collections with
    /// <c>Observe</c>: each collection is watched on its own client, one change stream per database per deployment.
    /// <see cref="AddCratisMongoDB"/> adds the same watcher, so calling both registers it once.
    /// </remarks>
    public static IServiceCollection AddMongoDBWatcher(this IServiceCollection services)
    {
        services.TryAddSingleton<IMongoDBWatcher, MongoDBWatcher>();
        return services;
    }

    static void ConfigureNamingPolicy(IServiceCollection services, MongoDBBuilder mongoDBBuilder)
    {
        if (mongoDBBuilder.NamingPolicy is not { } current)
        {
            return;
        }

        var previous = DatabaseExtensions.SetNamingPolicy(current);

        // Configuring MongoDB again for the same host replaces that host's own policy, so no other host is affected.
        if (previous is null || Equals(previous, current) || services.Any(_ => !_.IsKeyedService && ReferenceEquals(_.ImplementationInstance, previous)))
        {
            return;
        }

        services.AddSingleton<IHostedService>(sp => new NamingPolicyChangeWarning(
            previous,
            current,
            sp.GetService<ILogger<NamingPolicyChangeWarning>>() ?? NullLogger<NamingPolicyChangeWarning>.Instance));
    }

    static void AddServices(
        IServiceCollection services,
        MongoDBBuilder mongoDBBuilder,
        string? mongoDBConfigSectionPath = null,
        Action<MongoDBOptions>? configureOptions = default)
    {
        var optionsBuilder = AddOptions(services, configureOptions);
        if (!string.IsNullOrWhiteSpace(mongoDBConfigSectionPath))
        {
            optionsBuilder.BindConfiguration(mongoDBConfigSectionPath);
        }

        services.AddKeyedSingleton(WellKnownMongoDBDiagnostics.MeterName, (_, _) => new Meter(WellKnownMongoDBDiagnostics.MeterName));
        services.AddSingleton<IMeter<MongoDBClientFactory>>(sp => new Meter<MongoDBClientFactory>(sp.GetRequiredKeyedService<Meter>(WellKnownMongoDBDiagnostics.MeterName)));
        services.TryAddSingleton<IMeter<MongoDBWatcher>>(sp => new Meter<MongoDBWatcher>(sp.GetRequiredKeyedService<Meter>(WellKnownMongoDBDiagnostics.MeterName)));

        services.AddKeyedSingleton<IMeter<IMongoClient>>(Internals.MeterName, (sp, key) =>
        {
            var meter = sp.GetRequiredKeyedService<Meter>(key);
            return new Meter<IMongoClient>(meter);
        });

        if (mongoDBBuilder.NamingPolicy is not null)
        {
            services.AddSingleton(mongoDBBuilder.NamingPolicy);
        }

        services.AddSingleton(typeof(IMongoServerResolver), mongoDBBuilder.ServerResolverType);
        services.AddSingleton(typeof(IMongoDatabaseNameResolver), mongoDBBuilder.DatabaseNameResolverType);
        AddClientFactory(services);
        services.AddSingleton<IMongoDBClientFactory>(sp => sp.GetRequiredService<MongoDBClientFactory>());
        services.TryAddSingleton<IMongoDBOwnedClientFactory>(sp => sp.GetRequiredService<MongoDBClientFactory>());
        services.AddMongoDBWatcher();
        services.AddConnectionResolution();
        services.AddSingleton<IMongoDBConnections, MongoDBConnections>();

        // Resolved once per scope, so the client and the database of a scope always come from the same resolution.
        services.AddScoped(sp => sp.GetRequiredService<IMongoDBConnections>().Resolve());
        services.AddScoped(sp => sp.GetRequiredService<MongoDBConnection>().Client);
        services.AddScoped(sp =>
        {
            var connection = sp.GetRequiredService<MongoDBConnection>();
            return connection.Client.GetDatabase(connection.DatabaseName);
        });

        services.AddReadModelSinks();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MongoDBOptions>>(new MongoDBOptionsValidation(
            string.IsNullOrWhiteSpace(mongoDBConfigSectionPath) ? ConfigurationPath.Combine(DefaultSectionPaths) : mongoDBConfigSectionPath)));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MongoDBOptions>, MongoDBSinksOptionsValidation>());
        services.AddSingleton<IMongoDBSinks, MongoDBSinks>();
        services.AddScoped<IMongoDBReadModelDatabases, MongoDBReadModelDatabases>();

        // In a rehearsal or branch, collections read the rehearsal's or branch's documents on top of production's.
        services.TryAddSingleton<IMongoDBReadModelTombstones, ChronicleMongoDBReadModelTombstones>();
        services.AddScoped(typeof(IMongoCollection<>), typeof(MongoCollectionAdapter<>));

        AddReadModelCommandResolution(services);
    }

    /// <summary>
    /// Registers command-scoped, by-key resolution for the read models MongoDB holds a document per.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register with.</param>
    /// <remarks>
    /// This is what lets a read model held in MongoDB be injected into a command's <c>Handle()</c>, <c>Provide()</c>, or
    /// <c>CommandValidator&lt;&gt;</c> the same way a Chronicle- or Entity Framework Core-backed one is. MongoDB claims the
    /// read models as a fallback, so a provider that owns one keeps it regardless of the order the two are registered in.
    /// </remarks>
    static void AddReadModelCommandResolution(IServiceCollection services)
    {
        var readModelTypes = MongoDBReadModelForCommandResolver
            .DiscoverReadModelTypes(TypesServiceCollectionExtensions.CurrentTypeUniverse().All)
            .ToArray();

        if (readModelTypes.Length == 0)
        {
            return;
        }

        services.AddReadModelsForCommand(new MongoDBReadModelForCommandResolver(readModelTypes));
    }

    static void AddClientFactory(IServiceCollection services)
    {
        services.TryAddSingleton<SharedMongoDBClients>();

        // Self bindings can register the factory by type before this runs, which would leave its shared clients without
        // an owner. A factory registered as an instance or with a delegate is the application's own and stays.
        var byType = services.FirstOrDefault(_ =>
            !_.IsKeyedService &&
            _.Lifetime == ServiceLifetime.Singleton &&
            _.ServiceType == typeof(MongoDBClientFactory) &&
            _.ImplementationType == typeof(MongoDBClientFactory));
        if (byType is not null)
        {
            services.Remove(byType);
        }

        services.TryAddSingleton(sp => new MongoDBClientFactory(
            sp.GetRequiredService<IMongoServerResolver>(),
            sp.GetRequiredKeyedService<IMeter<IMongoClient>>(Internals.MeterName),
            sp.GetRequiredService<IOptions<MongoDBOptions>>(),
            sp.GetRequiredService<ILogger<MongoDBClientFactory>>(),
            sp.GetRequiredService<IMeter<MongoDBClientFactory>>(),
            sp.GetRequiredService<SharedMongoDBClients>()));
    }

    static MongoDBBuilder CreateMongoDBBuilder(Action<MongoDBBuilder>? configure)
    {
        var builder = new MongoDBBuilder();
        configure?.Invoke(builder);
        builder.Validate();
        return builder;
    }

    static OptionsBuilder<MongoDBOptions> AddOptions(IServiceCollection services, Action<MongoDBOptions>? configureOptions = default)
    {
        services.AddSingleton<IValidateOptions<MongoDBOptions>, DefaultMongoDBOptionsValidation>();
        var builder = services
            .AddOptions<MongoDBOptions>()
            .ValidateOnStart();

        if (configureOptions is not null)
        {
            services.PostConfigure(configureOptions);
        }

        return builder;
    }
}
