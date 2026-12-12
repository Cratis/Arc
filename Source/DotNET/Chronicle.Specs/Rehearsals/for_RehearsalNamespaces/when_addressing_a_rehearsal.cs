// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalNamespaces;

public class when_addressing_a_rehearsal : Specification
{
    EventStoreNamespaceName _namespace;

    void Because() => _namespace = RehearsalNamespaces.For("acme", new RehearsalName("Staging"));

    [Fact] void should_follow_the_namespace_with_the_lowercased_rehearsal() => _namespace.ShouldEqual(new EventStoreNamespaceName("acme~staging"));
}
