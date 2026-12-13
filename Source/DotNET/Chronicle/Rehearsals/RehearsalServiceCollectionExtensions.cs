// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Extension methods for linking the application's rehearsals to Chronicle.
/// </summary>
internal static class RehearsalServiceCollectionExtensions
{
    /// <summary>
    /// Link the declared rehearsals to Chronicle: register them with their merge setting, give work in a rehearsal the
    /// rehearsal's event store, run deliveries in the rehearsal their events belong to, and give the application the
    /// branches of its namespace.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>, after Chronicle registered its services.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    internal static IServiceCollection AddChronicleRehearsals(this IServiceCollection services)
    {
        services.TryAddSingleton<IChronicleRehearsals>(serviceProvider => new ChronicleRehearsals(
            serviceProvider.GetRequiredService<IRehearsals>(),
            serviceProvider.GetRequiredService<IChronicleClient>(),
            serviceProvider.GetService<ILogger<ChronicleRehearsals>>() ?? NullLogger<ChronicleRehearsals>.Instance));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IObserverDeliveryScope, RehearsalObserverDeliveryScope>());
        services.AddSingleton<IHostedService>(serviceProvider => new ChronicleRehearsalsRegistration(
            serviceProvider.GetRequiredService<IRehearsals>(),
            serviceProvider.GetRequiredService<IChronicleRehearsals>(),
            () => serviceProvider.GetRequiredService<IOptions<ChronicleClientOptions>>().Value.EventStore));

        DecorateEventStoreAccessor(services);

        // Read model stores read what a rehearsal or branch removed from where Chronicle stores its data.
        services.TryAddSingleton(serviceProvider => ChronicleStorage.ConfigurationFor(
            serviceProvider.GetService<IConfiguration>(),
            serviceProvider.GetRequiredService<IOptions<ChronicleClientOptions>>().Value.EventStore.Value));

        services.RemoveArcServiceBindingsFor(typeof(IBranches));
        services.TryAddScoped<IBranches>(serviceProvider => new RehearsalBranches(
            serviceProvider.GetRequiredService<IEventStore>(),
            serviceProvider.GetRequiredService<IChronicleClient>(),
            serviceProvider.GetRequiredService<IRehearsals>()));
        return services;
    }

    /// <summary>
    /// Get the event store of the production namespace the current work belongs to, whatever rehearsal it runs in.
    /// </summary>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/> of the current work.</param>
    /// <returns>The production <see cref="IEventStore"/>.</returns>
    internal static async Task<IEventStore> GetProductionEventStore(this IServiceProvider serviceProvider)
    {
        var eventStore = await serviceProvider.GetRequiredService<IEventStoreAccessor>().GetEventStore();
        var production = RehearsalNamespaces.ProductionOf(eventStore.Namespace);
        return production == eventStore.Namespace
            ? eventStore
            : await serviceProvider.GetRequiredService<IChronicleClient>().GetEventStore(eventStore.Name, production);
    }

    static void DecorateEventStoreAccessor(IServiceCollection services)
    {
        var registration = services.LastOrDefault(_ => _.ServiceType == typeof(IEventStoreAccessor) && !_.IsKeyedService);
        if (registration is null)
        {
            return;
        }

        services.Remove(registration);
        services.Add(ServiceDescriptor.Describe(
            typeof(IEventStoreAccessor),
            serviceProvider => new RehearsalEventStoreAccessor(
                Create(registration, serviceProvider),
                serviceProvider.GetRequiredService<IChronicleRehearsals>()),
            registration.Lifetime));
    }

    static IEventStoreAccessor Create(ServiceDescriptor registration, IServiceProvider serviceProvider) => registration switch
    {
        { ImplementationFactory: { } factory } => (IEventStoreAccessor)factory(serviceProvider),
        { ImplementationInstance: IEventStoreAccessor instance } => instance,
        _ => (IEventStoreAccessor)ActivatorUtilities.CreateInstance(serviceProvider, registration.ImplementationType!)
    };
}
