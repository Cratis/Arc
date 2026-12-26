// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Availability.for_AvailabilityExpression;

public class when_expanding_with : Specification
{
    string _result;

    void Because()
    {
        var catalog = new AvailabilityCatalog()
            .Add(AvailabilityDefinition.FromLines("Staff", new AvailabilityOr([new AvailableForAudience("Admin"), new AvailableForAudience("Operator")])))
            .Add(AvailabilityDefinition.FromLines("Nested", new AvailableWith("Staff"), new AvailableForAudience("Beta")));
        _result = AlternativeText.Of(new AvailabilityOr([new AvailableWith("Nested"), new AvailableForAudience("Owner")]).Alternatives(catalog));
    }

    [Fact] void should_replace_the_use_by_the_block_recursively() => _result.ShouldEqual("Admin+Beta|Operator+Beta|Owner");
}
