// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Expressions;
using Cratis.Arc.Screenplay.Emission.Naming;

namespace Cratis.Arc.Screenplay.for_LiteralConverter;

/// <summary>
/// The printer escapes a string literal, so a value reaches it exactly as the source states it.
/// </summary>
public class when_converting_a_string : Specification
{
    readonly ScreenplayNaming _naming = new();

    [Theory]
    [InlineData("He said \"hi\"")]
    [InlineData(" padded ")]
    [InlineData("two  spaces")]
    [InlineData("   ")]
    [InlineData("")]
    [InlineData("first\nsecond\tthird")]
    void should_keep_the_text(string text) => LiteralConverter.Convert(text, _naming).Value.ShouldEqual(text);

    [Fact] void should_keep_a_bool_as_a_bool() => LiteralConverter.Convert(true, _naming).Value.ShouldEqual(true);
    [Fact] void should_keep_nothing_as_nothing() => LiteralConverter.Convert(null, _naming).Value.ShouldBeNull();
}
