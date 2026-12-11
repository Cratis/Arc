// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Auditing.for_RequestAudit;

public class when_auditing_fails : given.an_admitted_request
{
    Exception _error;

    void Establish() => _audit.Record(Arg.Any<AuditRecord>()).Returns(ValueTask.FromException(new InvalidOperationException("store is down")));

    async Task Because() => _error = await Catch.Exception(async () => await RequestAudit.Record(_request, new(AuditAction.AvailabilityOverridesUsed, "alice", "acme", null)));

    [Fact] void should_not_fail_the_request() => _error.ShouldBeNull();
}
