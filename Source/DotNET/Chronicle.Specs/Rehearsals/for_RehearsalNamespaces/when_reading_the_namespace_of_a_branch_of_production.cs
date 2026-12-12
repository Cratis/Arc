// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalNamespaces;

public class when_reading_the_namespace_of_a_branch_of_production : Specification
{
    EventStoreNamespaceName _production;
    string? _rehearsal;

    void Because()
    {
        _production = RehearsalNamespaces.ProductionOf("Default~main~abcdefghij");
        _rehearsal = RehearsalNamespaces.RehearsalOf("Default~main~abcdefghij");
    }

    [Fact] void should_belong_to_the_production_namespace() => _production.ShouldEqual(EventStoreNamespaceName.Default);
    [Fact] void should_belong_to_no_rehearsal() => _rehearsal.ShouldBeNull();
}
