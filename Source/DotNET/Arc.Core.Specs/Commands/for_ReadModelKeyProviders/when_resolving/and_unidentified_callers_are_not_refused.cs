// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_unidentified_callers_are_not_refused : given.a_key_lookup
{
    Outcome[] _outcomes;

    void Because() => _outcomes =
    [
        Resolve<UnmarkedKey>(_unauthenticated, null),
        Resolve<UnmarkedKey>(_system, null),
        Resolve<UnmarkedKey>(_unauthenticated, false),
        Resolve<UnmarkedKey>(_system, false)
    ];

    [Fact] void should_supply_the_key_to_every_caller() => _outcomes.ShouldEachConformTo(outcome => Key.Equals(outcome.Key));

    public sealed class UnmarkedKey : SuppliesKey;
}
