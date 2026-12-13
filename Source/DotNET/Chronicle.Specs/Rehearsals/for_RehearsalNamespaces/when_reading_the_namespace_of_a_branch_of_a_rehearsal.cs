// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalNamespaces;

public class when_reading_the_namespace_of_a_branch_of_a_rehearsal : Specification
{
    EventStoreNamespaceName _namespace;
    EventStoreNamespaceName _production;
    string? _rehearsal;
    bool _isBranch;

    void Establish() => _namespace = "acme~staging~abcdefghij";

    void Because()
    {
        _production = RehearsalNamespaces.ProductionOf(_namespace);
        _rehearsal = RehearsalNamespaces.RehearsalOf(_namespace);
        _isBranch = RehearsalNamespaces.IsBranch(_namespace);
    }

    [Fact] void should_belong_to_the_production_namespace() => _production.ShouldEqual(new EventStoreNamespaceName("acme"));
    [Fact] void should_belong_to_the_rehearsal() => _rehearsal.ShouldEqual("staging");
    [Fact] void should_be_a_branch() => _isBranch.ShouldBeTrue();
}
