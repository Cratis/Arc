// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario.operations;

public class when_a_real_constraint_rejects_the_commit_with_after_commit : Specification
{
    CommandScenario<StartOnboardingWithAfterCommit> _scenario;
    IOnboardingReservations _reservations;
    EventSourceId _newPartner;
    EventSourceId _delivery;
    CommandResult _result;

    async Task Establish()
    {
        _newPartner = EventSourceId.New();
        _delivery = EventSourceId.New();
        _reservations = Substitute.For<IOnboardingReservations>();
        _scenario = new();
        _scenario.Services.AddSingleton(_reservations);
        await _scenario.EventScenario.Given.ForEventSource(EventSourceId.New()).Events(new PartnerOnboardingStarted("ORG-AFTER-COMMIT-REJECTED"));
    }

    async Task Because() => _result = await _scenario.Execute(new(_newPartner, "ORG-AFTER-COMMIT-REJECTED", _delivery));
    async Task Destroy() => await _scenario.DisposeAsync();

    [Fact] void should_fail_the_actual_constraint_check() => _result.ValidationResults.Any(result => result.Reason == ValidationResultReason.ConstraintViolation).ShouldBeTrue();
    [Fact] void should_report_known_noncommit() => _result.Recovery.CommitDisposition.ShouldEqual(CommandCommitDisposition.NotCommitted);
    [Fact] void should_report_after_commit_as_skipped() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Skipped);
    [Fact] async Task should_never_call_after_commit() => (await _scenario.EventScenario.EventLog.HasEventsFor(_delivery)).ShouldBeFalse();

    [Command]
    public record StartOnboardingWithAfterCommit(EventSourceId EventSourceId, string OrganizationNumber, EventSourceId DeliveryId)
    {
        public (PartnerOnboardingStarted Event, NotifyOnboardingStarted Operation) Handle() =>
            (new(OrganizationNumber), new(EventSourceId, DeliveryId));
    }
}
