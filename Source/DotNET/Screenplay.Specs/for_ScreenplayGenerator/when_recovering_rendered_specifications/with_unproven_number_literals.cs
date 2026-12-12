// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_unproven_number_literals : for_ScreenplayGenerator.given.a_generated_document
{
    [Theory]
    [InlineData("@event.Smallest == _smallest", "@event.Largest == _largest")]
    [InlineData("_id, @event => @event.Largest", "new RecordId(Guid.Empty), @event => @event.Largest")]
    [InlineData("static readonly long _largest = 9007199254740991L;", "static readonly long _largest = 9007199254740991L; static when_input_values() => _largest = 42L;")]
    [InlineData("_fraction));", "0.100000000000000021m));")]
    [InlineData("9007199254740991L", "9007199254740993L")]
    void should_refuse_only_the_unproven_specification(string original, string replacement)
    {
        Generate(
            new ScreenplayOptions { Domain = "Numbers", Module = "Numbers", SegmentsToSkip = 1, AuthoringOnlyConstructs = true },
            RenderedNumberLiteralSources.Sources(inputValues: RenderedNumberLiteralSources.InputValues.Replace(original, replacement, StringComparison.Ordinal)));

        AssertDocument();
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == "SP0039").Count().ShouldEqual(1);
        Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Name.ShouldEqual("LiteralValues");
    }

    [Fact]
    void should_not_combine_assertions_that_can_match_different_events()
    {
        Generate(
            new ScreenplayOptions { Domain = "Numbers", Module = "Numbers", SegmentsToSkip = 1, AuthoringOnlyConstructs = true },
            RenderedNumberLiteralSources.Sources(slice: RenderedNumberLiteralSources.Slice.Replace(
                "public NumbersRecorded Handle() => new(Largest, Smallest, Whole, Fraction);",
                "public NumbersRecorded[] Handle() => [new(Largest, 1L, Whole, Fraction), new(1L, Smallest, Whole, Fraction)];",
                StringComparison.Ordinal)));

        Result.Diagnostics.Where(diagnostic => diagnostic.Code == "SP0039").Count().ShouldEqual(1);
        Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Name.ShouldEqual("LiteralValues");
    }
}
