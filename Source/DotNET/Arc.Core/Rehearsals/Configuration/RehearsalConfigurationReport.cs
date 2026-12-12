// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Reports at startup, for information only, the integrations that have no value of their own in a rehearsal and use production's.
/// </summary>
/// <param name="integrations">The <see cref="RehearsalIntegration"/> registrations.</param>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="configuration">The <see cref="IRehearsalConfiguration"/>, whose production configuration holds the rehearsal values.</param>
/// <param name="logger">The logger.</param>
public class RehearsalConfigurationReport(
    IEnumerable<RehearsalIntegration> integrations,
    IRehearsals rehearsals,
    IRehearsalConfiguration configuration,
    ILogger<RehearsalConfigurationReport> logger) : IHostedService
{
    /// <summary>
    /// Gets the integrations without a value of their own in each rehearsal.
    /// </summary>
    /// <returns>The rehearsal and the integration, for each pair that falls back to production.</returns>
    public IEnumerable<(RehearsalName Rehearsal, RehearsalIntegration Integration)> FallingBackToProduction() =>
        from rehearsal in rehearsals.All
        from integration in integrations.DistinctBy(_ => (_.Name, _.Section))
        where !configuration.For(null).GetSection(RehearsalConfiguration.KeyFor(rehearsal.Name, integration.Section)).Exists()
        select (rehearsal.Name, integration);

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var (rehearsal, integration) in FallingBackToProduction())
        {
            logger.IntegrationUsesProductionConfiguration(integration.Name, rehearsal.Value, integration.Section);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
