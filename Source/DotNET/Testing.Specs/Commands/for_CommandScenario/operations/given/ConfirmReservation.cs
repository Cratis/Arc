// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Testing.Commands.for_CommandScenario.operations.given;

public sealed record ConfirmReservation(Guid ReservationKey) : ICommandOperation
{
    public void Execute()
    {
    }

    public Task AfterCommit(ICapacityReservations reservations, CancellationToken cancellationToken) =>
        reservations.Reserve(ReservationKey, "confirmed", 1, cancellationToken);
}
