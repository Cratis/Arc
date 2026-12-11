// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;

namespace Cratis.Arc.Screenplay.Embedded.for_EmbeddedBuild.for_ReusableGeneration;

public class when_reusing_with_an_invalid_escape_in_a_remembered_warning : Specification
{
    [Theory]
    [InlineData("SP0001\t\t1\t1\tbad \\q escape")]
    [InlineData("SP0001\t\t1\t1\tdangling backslash \\")]
    [InlineData("SP0001\tfile\\\t1\t1\tmessage")]
    public void should_not_decode_it(string line) => ReplayableWarning.TryDecode(line, out _).ShouldBeFalse();

    [Fact] void should_decode_every_valid_escape() =>
        ReplayableWarning.TryDecode("SP0001\ta\\tb\t1\t2\tc\\\\d\\r\\ne", out var warning).ShouldBeTrue();
}
