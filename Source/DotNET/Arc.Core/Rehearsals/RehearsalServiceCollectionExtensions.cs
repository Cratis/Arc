// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;
using Cratis.Arc.Introspection;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.Configuration;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for declaring rehearsals with a service collection.
/// </summary>
public static class RehearsalServiceCollectionExtensions
{
    /// <summary>
    /// Declares a rehearsal: a stage inside the production deployment that an authorized caller can select per request.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <param name="name">The name of the rehearsal.</param>
    /// <param name="configure">Optional configuration of its description, availability preset and Chronicle settings.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    /// <exception cref="InvalidRehearsalName">The name cannot name a rehearsal.</exception>
    /// <exception cref="DuplicateRehearsal">A rehearsal with the same name is already declared.</exception>
    public static IServiceCollection AddRehearsal(this IServiceCollection services, string name, Action<RehearsalBuilder>? configure = null)
    {
        if (!RehearsalName.IsValid(name))
        {
            throw new InvalidRehearsalName(name);
        }

        var rehearsalName = new RehearsalName(name);
        if (services.Any(_ => _.ServiceType == typeof(RehearsalDefinition) && _.ImplementationInstance is RehearsalDefinition existing && rehearsalName.Matches(existing.Name.Value)))
        {
            throw new DuplicateRehearsal(rehearsalName);
        }

        var builder = new RehearsalBuilder(rehearsalName);
        configure?.Invoke(builder);
        services.AddSingleton(builder.Build());
        services.TryAddSingleton<IRehearsals, DeclaredRehearsals>();
        return services;
    }

    /// <summary>
    /// Adds what resolves the rehearsal context of requests and decides what callers may switch. Arc calls this itself.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddRehearsalServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IRehearsals, DeclaredRehearsals>();
        services.TryAddScoped<ISwitchingPolicy, SwitchingPolicy>();
        services.TryAddSingleton<IRehearsalAccessor, RehearsalAccessor>();
        services.TryAddSingleton<IReadModelOverlays, ReadModelOverlays>();
        services.TryAddScoped<IRehearsalResolver, RehearsalResolver>();
        services.TryAddScoped<RehearsalSelection>();
        services.TryAddScoped<SwitchingDiscovery>();
        services.TryAddSingleton<IAudit>(serviceProvider => new LoggingAudit(serviceProvider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance));
        services.TryAddSingleton<IRehearsalConfiguration>(serviceProvider => new RehearsalConfiguration(
            serviceProvider.GetService<IConfiguration>() ?? new ConfigurationBuilder().Build(),
            serviceProvider.GetRequiredService<IRehearsalAccessor>()));
        if (!services.Any(_ => _.ServiceType == typeof(RehearsalConfigurationReport)))
        {
            services.AddSingleton(serviceProvider => new RehearsalConfigurationReport(
                serviceProvider.GetServices<RehearsalIntegration>(),
                serviceProvider.GetRequiredService<IRehearsals>(),
                serviceProvider.GetRequiredService<IRehearsalConfiguration>(),
                serviceProvider.GetService<ILogger<RehearsalConfigurationReport>>() ?? NullLogger<RehearsalConfigurationReport>.Instance));
            services.AddSingleton<IHostedService>(serviceProvider => serviceProvider.GetRequiredService<RehearsalConfigurationReport>());
        }
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDiscoveryEndpointContributor, RehearsalDiscoveryEndpoints>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, LegacyOverrideSettingsStartup>());
        return services;
    }
}
