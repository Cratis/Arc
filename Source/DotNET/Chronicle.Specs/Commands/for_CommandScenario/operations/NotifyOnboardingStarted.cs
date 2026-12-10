// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario.operations;

public record NotifyOnboardingStarted(Cratis.Chronicle.Events.EventSourceId Partner, Cratis.Chronicle.Events.EventSourceId Delivery) : ICommandOperation
{
    public void Execute()
    {
    }

    public Task AfterCommit(IEventLog eventLog) => eventLog.Append(Delivery, new PartnerAdminInvited(Partner));
}
