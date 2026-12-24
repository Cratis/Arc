// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_the_provider_accepts_any_caller : given.a_key_lookup
{
    Outcome[] _outcomes;

    void Because() => _outcomes =
    [
        Resolve<MarkedKey>(_unauthenticated, true),
        Resolve<MarkedKey>(_system, true),
        Resolve<MarkedKey>(_ordinary, true)
    ];

    [Fact] void should_supply_the_key_to_every_caller() => _outcomes.ShouldEachConformTo(outcome => Key.Equals(outcome.Key));

    public sealed class MarkedKey : SuppliesKey, IAcceptsAnyCaller;
}
