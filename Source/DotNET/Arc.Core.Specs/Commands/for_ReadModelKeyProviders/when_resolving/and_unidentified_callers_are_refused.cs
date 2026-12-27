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
        _forUnauthenticated = Resolve<UnmarkedKey>(_unauthenticated);
        _forSystem = Resolve<UnmarkedKey>(_system);
        _callsForUnidentified = provider.Calls;
        _forOrdinary = Resolve<UnmarkedKey>(_ordinary);
    }

    [Fact] void should_refuse_an_unauthenticated_caller() => _forUnauthenticated.Refusal.ShouldEqual(ReadModelKeyRefusal.UnauthenticatedCaller);
    [Fact] void should_refuse_a_system_caller() => _forSystem.Refusal.ShouldEqual(ReadModelKeyRefusal.SystemCaller);
    [Fact] void should_not_invoke_the_provider_for_refused_callers() => _callsForUnidentified.ShouldEqual(0);
    [Fact] void should_supply_the_key_to_an_ordinary_caller() => _forOrdinary.Key.ShouldEqual(Key);

    [Fact] void should_record_each_refusal() => _logger.Refusals.Count.ShouldEqual(2);
    [Fact] void should_not_log_lookup_values() => _logger.Refusals.ShouldEachConformTo(message =>
        !message.Contains(Key, StringComparison.Ordinal) && !message.Contains(AnonymousClaim, StringComparison.Ordinal) && !message.Contains("[System]", StringComparison.Ordinal));
    [Fact] void should_not_warn() => _logger.Warnings.ShouldBeEmpty();

    public sealed class UnmarkedKey : SuppliesKey;
}
