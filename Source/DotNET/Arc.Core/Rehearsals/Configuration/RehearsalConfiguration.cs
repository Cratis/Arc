// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents the default <see cref="IRehearsalConfiguration"/>, overlaying the <c>rehearsals:&lt;Name&gt;</c> section on production.
/// </summary>
/// <param name="configuration">The configuration of the application.</param>
/// <param name="rehearsals">The <see cref="IRehearsalAccessor"/> giving the rehearsal of the current work.</param>
[IgnoreConvention]
public class RehearsalConfiguration(IConfiguration configuration, IRehearsalAccessor rehearsals) : IRehearsalConfiguration
{
    /// <summary>
    /// The section holding the values for each rehearsal.
    /// </summary>
    public const string Section = "rehearsals";

    readonly ConcurrentDictionary<string, IConfiguration> _overlays = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public IConfiguration Current => For(rehearsals.Current.Name);

    /// <summary>
    /// Gets the path of a key for a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The rehearsal.</param>
    /// <param name="key">The production key.</param>
    /// <returns>The key at which the rehearsal's value lives.</returns>
    public static string KeyFor(RehearsalName rehearsal, string key) => ConfigurationPath.Combine(Section, rehearsal.Value, key);

    /// <summary>
    /// Creates the configuration as a rehearsal sees it, over a configuration.
    /// </summary>
    /// <param name="configuration">The configuration of the application.</param>
    /// <param name="rehearsal">The rehearsal.</param>
    /// <returns>The <see cref="IConfiguration"/>, which follows changes to the configuration.</returns>
    public static IConfiguration Overlay(IConfiguration configuration, RehearsalName rehearsal) =>
        new ConfigurationBuilder()
            .AddConfiguration(configuration, shouldDisposeConfiguration: false)
            .AddConfiguration(configuration.GetSection(ConfigurationPath.Combine(Section, rehearsal.Value)), shouldDisposeConfiguration: false)
            .Build();

    /// <inheritdoc/>
    public IConfiguration For(RehearsalName? rehearsal) =>
        rehearsal is null ? configuration : _overlays.GetOrAdd(rehearsal.Value, static (name, root) => Overlay(root, name), configuration);
}
