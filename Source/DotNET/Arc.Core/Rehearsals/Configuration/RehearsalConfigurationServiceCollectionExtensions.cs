// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Rehearsals.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for configuration that differs per rehearsal.
/// </summary>
public static class RehearsalConfigurationServiceCollectionExtensions
{
    /// <summary>
    /// Binds options from a configuration section for production and for each rehearsal. A rehearsal reads
    /// <c>rehearsals:&lt;Name&gt;:&lt;section&gt;</c> and falls back to the production value of every key it does not set.
    /// </summary>
    /// <typeparam name="TOptions">The type of the options.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <param name="section">The production configuration section, such as <c>PartnerApi</c>.</param>
    /// <param name="bind">Binds the options from the section as the rehearsal sees it.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    /// <remarks>
    /// Read the options of the current rehearsal through <see cref="IRehearsalOptions{TOptions}"/>. <c>IOptions&lt;TOptions&gt;</c> keeps
    /// returning the production options.
    /// </remarks>
    public static IServiceCollection AddRehearsalOptions<TOptions>(this IServiceCollection services, string section, Action<TOptions, IConfiguration> bind)
        where TOptions : class
    {
        services.AddOptions<TOptions>();
        services.AddSingleton<IConfigureOptions<TOptions>>(serviceProvider =>
            new ConfigureRehearsalOptions<TOptions>(section, bind, serviceProvider.GetRequiredService<IRehearsalConfiguration>()));
        services.AddSingleton<IRehearsalOptions<TOptions>, RehearsalOptions<TOptions>>();
        services.AddSingleton(new RehearsalIntegration(typeof(TOptions).Name, section));
        return services;
    }

    /// <summary>
    /// Binds options from a configuration section for production and for each rehearsal with the configuration binder.
    /// </summary>
    /// <typeparam name="TOptions">The type of the options.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <param name="section">The production configuration section, such as <c>PartnerApi</c>.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    [RequiresUnreferencedCode("Binding with the configuration binder reads the members of TOptions with reflection.")]
    [RequiresDynamicCode("Binding with the configuration binder may create generic types at runtime.")]
    public static IServiceCollection AddRehearsalOptions<TOptions>(this IServiceCollection services, string section)
        where TOptions : class =>
        services.AddRehearsalOptions<TOptions>(section, static (options, configuration) => configuration.Bind(options));

    /// <summary>
    /// Registers a service that is created once for production and once for each rehearsal, from the configuration section as that
    /// rehearsal sees it. Resolving <typeparamref name="TService"/> gives the instance of the rehearsal the current work runs in.
    /// </summary>
    /// <typeparam name="TService">The type of the service, such as a client holding its configuration.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <param name="section">The production configuration section, such as <c>PartnerApi</c>.</param>
    /// <param name="factory">Creates the service from the section as its rehearsal sees it.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddPerRehearsal<TService>(this IServiceCollection services, string section, Func<IServiceProvider, IConfiguration, TService> factory)
        where TService : class
    {
        services.AddSingleton(new RehearsalInstanceRegistration<TService>(section, factory));
        services.AddSingleton<IRehearsalInstances<TService>, RehearsalInstances<TService>>();
        services.AddTransient(serviceProvider => serviceProvider.GetRequiredService<IRehearsalInstances<TService>>().Current);
        services.AddSingleton(new RehearsalIntegration(typeof(TService).Name, section));
        return services;
    }
}
