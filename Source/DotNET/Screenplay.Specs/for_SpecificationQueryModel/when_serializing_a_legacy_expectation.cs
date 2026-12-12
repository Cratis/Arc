// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_SpecificationQueryModel;

public class when_serializing_a_legacy_expectation
{
    [Fact]
    void should_omit_the_unset_outcome()
    {
        var query = new SpecificationQueryModel("Lookup", [new("id", new LiteralSource("A"))], [new("name", new LiteralSource("Example"))]);

        var serialized = JsonSerializer.SerializeToElement(query);

        serialized.TryGetProperty("Outcome", out _).ShouldBeFalse();
    }
}
