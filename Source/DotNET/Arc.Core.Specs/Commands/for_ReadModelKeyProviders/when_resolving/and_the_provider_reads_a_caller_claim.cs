// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_the_provider_reads_a_caller_claim : given.a_key_lookup
{
    Outcome _whenAllowed;
    Outcome _whenRefusing;
    Outcome _whenMarked;

    void Because()
    {
        _whenAllowed = Resolve<CallerSubject>(_system, false);
        _whenRefusing = Resolve<CallerSubject>(_system, true);
        _whenMarked = Resolve<MarkedClaim>(_system, true);
    }

    [Fact] void should_stay_missing_when_the_baseline_is_disabled() => _whenAllowed.Refusal.ShouldEqual(ReadModelKeyRefusal.Missing);
    [Fact] void should_name_the_caller_when_refusing() => _whenRefusing.Refusal.ShouldEqual(ReadModelKeyRefusal.SystemCaller);
    [Fact] void should_still_refuse_a_marked_claim_provider() => _whenMarked.Refusal.ShouldEqual(ReadModelKeyRefusal.Missing);

    public sealed class MarkedClaim() : CallerClaim("sub"), IAcceptsAnyCaller;
}
