// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Suspensions;

namespace Cratis.Arc.Availability.for_InMemorySuspensionSource;

public class when_resuming_after_the_clock_moved_back : Specification
{
    static readonly Type Invoice = typeof(given.Fleet.Billing.InvoiceCommand);
    static readonly Type Scores = typeof(given.Fleet.Quality.ScoresReadModel);
    ClockMovingBack _time;
    InMemorySuspensionSource _source;
    SuspendedParts _forTheTenant;
    SuspendedParts _forTheUser;

    void Establish()
    {
        _time = new(new DateTimeOffset(2026, 3, 4, 12, 0, 0, TimeSpan.Zero));
        _source = new(_time);
    }

    async Task Because()
    {
        await _source.Suspend(AudienceLevel.User, "alice", PartPaths.For(Invoice));
        await _source.Suspend(AudienceLevel.Tenant, "acme", PartPaths.For(Invoice));
        await _source.Suspend(AudienceLevel.Tenant, "acme", PartPaths.For(Scores));
        _time.MoveBack(TimeSpan.FromMinutes(5));
        await _source.Resume(AudienceLevel.Tenant, "acme", PartPaths.For(Invoice));
        await _source.Resume(AudienceLevel.Tenant, "acme", PartPaths.For(Scores));
        _forTheTenant = SuspendedParts.From(await _source.GetDecisions(new AudienceSubject("acme", null)));
        _forTheUser = SuspendedParts.From(await _source.GetDecisions(new AudienceSubject("acme", "alice")));
    }

    [Fact] void should_resume_the_part_for_the_tenant() => _forTheTenant.Covers(Invoice).ShouldBeFalse();
    [Fact] void should_resume_every_part_that_was_resumed() => _forTheTenant.Covers(Scores).ShouldBeFalse();
    [Fact] void should_keep_the_suspension_at_the_user_level() => _forTheUser.Covers(Invoice).ShouldBeTrue();

    sealed class ClockMovingBack(DateTimeOffset now) : TimeProvider
    {
        DateTimeOffset _now = now;

        public void MoveBack(TimeSpan by) => _now -= by;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
