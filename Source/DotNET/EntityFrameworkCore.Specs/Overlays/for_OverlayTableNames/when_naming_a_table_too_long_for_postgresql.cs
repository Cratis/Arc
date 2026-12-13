// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_OverlayTableNames;

public class when_naming_a_table_too_long_for_postgresql : Specification
{
    string _name;

    void Because() => _name = OverlayTableNames.For(new string('a', 60), "staging", DatabaseType.PostgreSql);

    [Fact] void should_fit_the_limit() => _name.Length.ShouldEqual(63);
    [Fact] void should_end_with_the_suffix() => _name.EndsWith("~staging", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_keep_a_hash_of_the_full_name_before_the_suffix() => _name.Split('~')[1].Length.ShouldEqual(16);
}
