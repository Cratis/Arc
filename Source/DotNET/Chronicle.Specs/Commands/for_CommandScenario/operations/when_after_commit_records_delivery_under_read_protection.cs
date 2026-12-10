// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario.operations;

public class when_after_commit_records_delivery_under_read_protection : Specification
{
    CommandScenario<StartPartnerOnboardingWithNotification> _scenario;
    EventSourceId _partner;
    EventSourceId _delivery;
    CommandResult _result;

    void Establish()
    {
        _partner = EventSourceId.New();
        _delivery = EventSourceId.New();
        _scenario = new();
    }

    async Task Because() => _result = await _scenario.Execute(new(_partner, "ORG-AFTER-COMMIT", _delivery));
    async Task Destroy() => await _scenario.DisposeAsync();

    [Fact] void should_succeed() => _result.ShouldBeSuccessful();
    [Fact] void should_report_committed_facts() => _result.Recovery.CommitDisposition.ShouldEqual(CommandCommitDisposition.Committed);
    [Fact] void should_complete_after_commit() => _scenario.ShouldHaveCompletedAfterCommit<NotifyOnboardingStarted>();
    [Fact] void should_not_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeFalse();
    [Fact] async Task should_persist_the_command_event() => (await _scenario.EventLog.HasEventsFor(_partner)).ShouldBeTrue();
    [Fact] async Task should_persist_the_delivery_event_appended_after_commit() => (await _scenario.EventLog.HasEventsFor(_delivery)).ShouldBeTrue();
}
