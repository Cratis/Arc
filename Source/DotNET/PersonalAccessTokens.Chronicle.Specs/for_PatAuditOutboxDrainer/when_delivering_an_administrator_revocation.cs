// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Identity.Callers;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Testing.ReadModels;

namespace Cratis.Arc.PersonalAccessTokens.Chronicle.for_PatAuditOutboxDrainer;

public class when_delivering_an_administrator_revocation : given.an_audit_outbox
{
    static readonly CallerPersonId Administrator = new("person-two");

    AppendedEvent[] _events;
    PatAuditEntry _entry;

    void Establish()
    {
        _revocation = _revocation with { Administrator = Administrator };
        _pending[1] = _revocation;
    }

    async Task Because()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await _drainer.Drain(cancellation);
        _pending.Add(_revocation);
        await _drainer.Drain(cancellation);
        _events = await Events();
        using var scenario = new ReadModelScenario<PatAuditEntry>().WithProjection(new PatAuditProjection().Define);
        await scenario.ProcessAppendedEvents(_events);
        _entry = scenario.Instance!;
    }

    [Fact]
    void should_append_the_administrator_revocation_once_instead_of_an_owner_revocation()
    {
        _events.Select(@event => @event.Context.EventType.Id).ShouldEqual(new[]
        {
            typeof(PatIssued).GetEventType().Id,
            typeof(PatRevokedByTenantAdministrator).GetEventType().Id
        });
        JsonSerializer.Serialize(_events[1].Content).Contains(Administrator.Value, StringComparison.Ordinal).ShouldBeTrue();
    }

    [Fact]
    void should_set_the_revocation_timestamp_in_the_tenant_listing() => _entry.RevokedAt.ShouldEqual(_revocation.OccurredAt);

    [Fact]
    void should_never_serialize_token_secret_verifier_or_account_key()
    {
        var serialized = JsonSerializer.Serialize(_events) + JsonSerializer.Serialize(_entry) + JsonSerializer.Serialize(_revocation);
        foreach (var forbidden in new[] { ForbiddenToken, ForbiddenSecret, ForbiddenVerifier, "\"Token\"", "\"Secret\"", "\"Verifier\"", "\"AccountKey\"" })
        {
            serialized.Contains(forbidden, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        }
    }
}
