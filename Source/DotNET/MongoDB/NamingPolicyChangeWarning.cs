// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Warns when the host starts if configuring it changed the MongoDB names of every host in the process.
/// </summary>
/// <param name="previous">The naming policy the process used before this host was configured.</param>
/// <param name="current">The naming policy this host put in its place.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
sealed class NamingPolicyChangeWarning(INamingPolicy previous, INamingPolicy current, ILogger<NamingPolicyChangeWarning> logger) : IHostedService
{
    const int MaxDifferences = 5;

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var readModelTypes = MongoDBReadModelForCommandResolver.DiscoverReadModelTypes(TypesServiceCollectionExtensions.CurrentTypeUniverse().All);
        var differences = NamingPolicyDifferences.Find(previous, current, readModelTypes).Take(MaxDifferences).ToArray();
        if (differences.Length > 0)
        {
            logger.NamingPolicyChanged(
                previous.GetType().FullName ?? previous.GetType().Name,
                current.GetType().FullName ?? current.GetType().Name,
                string.Join("; ", differences));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
