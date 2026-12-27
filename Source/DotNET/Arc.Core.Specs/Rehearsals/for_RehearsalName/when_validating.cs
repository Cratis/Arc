// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.for_RehearsalName;

public class when_validating
{
    [Theory]
    [InlineData("Staging", true)]
    [InlineData("s", true)]
    [InlineData("Partner-Test-2", true)]
    [InlineData("A234567890123456789012345678901b", true)]
    [InlineData("A2345678901234567890123456789012c", false)]
    [InlineData("2Staging", false)]
    [InlineData("-Staging", false)]
    [InlineData("Staging_1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("Production", false)]
    [InlineData("production", false)]
    [InlineData("MAIN", false)]
    [InlineData("Staging\n", false)]
    [InlineData("Production\n", false)]
    public void should_accept_only_names_that_can_name_a_rehearsal(string? name, bool valid) => RehearsalName.IsValid(name).ShouldEqual(valid);

    [Fact]
    public void should_lowercase_the_physical_name() => new RehearsalName("Staging").PhysicalName.ShouldEqual("staging");
}
