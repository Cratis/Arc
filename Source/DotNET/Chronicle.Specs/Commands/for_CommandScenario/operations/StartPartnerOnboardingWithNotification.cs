// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario.operations;

[Command, ReadProtection(ReadProtectionMode.On)]
public record StartPartnerOnboardingWithNotification(EventSourceId EventSourceId, string OrganizationNumber, EventSourceId DeliveryId)
{
    public (PartnerOnboardingStarted Event, NotifyOnboardingStarted Operation) Handle() =>
        (new(OrganizationNumber), new(EventSourceId, DeliveryId));
}
