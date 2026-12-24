// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_only_some_produced_event_properties_are_proven
{
    [Theory]
    [InlineData("new(Id, Label)", "Id=Id,Label=Label")]
    [InlineData("new(Label, Id)", "Id=Label,Label=Id")]
    [InlineData("new(Id, Label.ToUpperInvariant())", "Id=Id")]
    [InlineData("new(\"fixed\", \"fixed\")", "")]
    public void should_state_only_the_proven_mappings(string construction, string expected)
    {
        var contribution = IdentityScenarios.Analyze(false, IdentityScenarios.StringInputs, $"ProjectRegistered Handle() => {construction};", true);

        var mappings = contribution.Facts.OfType<ProductionMappingFact>().Single().Definition.Mappings;
        string.Join(',', mappings.Select(mapping => $"{mapping.EventProperty}={mapping.SourceProperty}")).ShouldEqual(expected);
    }
}
