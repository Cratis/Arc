// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Represents the hosted service that registers the declared rehearsals with Chronicle in the default namespace when
/// the application starts.
/// </summary>
/// <param name="declared">The declared <see cref="IRehearsals"/>.</param>
/// <param name="rehearsals">The <see cref="IChronicleRehearsals"/>.</param>
/// <param name="eventStore">Gives the name of the event store the application uses.</param>
/// <remarks>
/// It runs in the background, so a Chronicle that is not reachable yet does not hold the application back. The
/// rehearsals of any other namespace are registered the first time work runs in them.
/// </remarks>
[IgnoreConvention]
public class ChronicleRehearsalsRegistration(IRehearsals declared, IChronicleRehearsals rehearsals, Func<EventStoreName> eventStore) : BackgroundService
{
    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        declared.All.Count == 0
            ? Task.CompletedTask
            : rehearsals.RegisterAll(eventStore(), EventStoreNamespaceName.Default, stoppingToken);
}
