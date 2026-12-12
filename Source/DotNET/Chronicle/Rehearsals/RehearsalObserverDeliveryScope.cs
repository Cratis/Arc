// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle.Observation;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Represents an <see cref="IObserverDeliveryScope"/> that runs every delivery of a reactor, reducer or occurrence in the
/// rehearsal its events belong to.
/// </summary>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="accessor">The <see cref="IRehearsalAccessor"/> the delivery enters the rehearsal on.</param>
/// <remarks>
/// A delivery in the rehearsal <c>Staging</c> resolves its dependencies inside the rehearsal: configuration bound with
/// <c>AddRehearsalOptions</c>, instances kept per rehearsal with <c>AddPerRehearsal</c>, and the event store any command it
/// runs appends to. A delivery in production, or in a branch of main, runs in production. A rehearsal the application no
/// longer declares still runs as a rehearsal, with production's configuration where it has none of its own.
/// </remarks>
[IgnoreConvention]
public class RehearsalObserverDeliveryScope(IRehearsals rehearsals, IRehearsalAccessor accessor) : IObserverDeliveryScope
{
    /// <inheritdoc/>
    public IDisposable Enter(ObserverDeliveryContext context) => accessor.Enter(RehearsalFor(context));

    RehearsalDefinition? RehearsalFor(ObserverDeliveryContext context)
    {
        if (RehearsalNamespaces.RehearsalOf(context.Namespace) is not { } physical)
        {
            return null;
        }

        return rehearsals.TryGet(physical, out var rehearsal)
            ? rehearsal
            : new RehearsalDefinition(new RehearsalName(physical), string.Empty, [], [], RehearsalChronicleSettings.Default);
    }
}
