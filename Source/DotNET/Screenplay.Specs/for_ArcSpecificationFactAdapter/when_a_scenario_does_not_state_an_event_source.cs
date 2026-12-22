// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_does_not_state_an_event_source : Specification
{
    AdapterContribution _contribution = null!;

    void Because() => _contribution = IdentityScenarios.Analyze(true, IdentityScenarios.StringInputs, IdentityScenarios.ReturnsEvent, false);

    [Fact] void should_retain_the_scenario() => _contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
    [Fact] void should_not_add_any_identity_evidence() => _contribution.Facts.Where(IdentityScenarios.IsIdentityFact).ShouldBeEmpty();
}
