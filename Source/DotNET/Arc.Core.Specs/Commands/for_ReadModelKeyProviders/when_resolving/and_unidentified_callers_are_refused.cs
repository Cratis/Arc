// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_unidentified_callers_are_refused : given.a_key_lookup
{
    Outcome _forUnauthenticated;
    Outcome _forSystem;
    Outcome _forOrdinary;
    int _callsForUnidentified;

    void Because()
    {
        var provider = (UnmarkedKey)((ILookUpByKeyProvider)new LookUpByAttribute<UnmarkedKey>()).Provider;
        _forUnauthenticated = Resolve<UnmarkedKey>(_unauthenticated, true);
        _forSystem = Resolve<UnmarkedKey>(_system, true);
        _callsForUnidentified = provider.Calls;
        _forOrdinary = Resolve<UnmarkedKey>(_ordinary, true);
    }

    [Fact] void should_refuse_an_unauthenticated_caller() => _forUnauthenticated.Refusal.ShouldEqual(ReadModelKeyRefusal.UnauthenticatedCaller);
    [Fact] void should_refuse_a_system_caller() => _forSystem.Refusal.ShouldEqual(ReadModelKeyRefusal.SystemCaller);
    [Fact] void should_not_invoke_the_provider_for_refused_callers() => _callsForUnidentified.ShouldEqual(0);
    [Fact] void should_supply_the_key_to_an_ordinary_caller() => _forOrdinary.Key.ShouldEqual(Key);

    public sealed class UnmarkedKey : SuppliesKey;
}
