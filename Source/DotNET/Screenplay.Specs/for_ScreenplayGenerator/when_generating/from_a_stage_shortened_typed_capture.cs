// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_stage_shortened_typed_capture : a_generated_document
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_the_capture_the_qualified_form_is(bool keyIsEventSource)
    {
        var qualified = typed_capture_source.Files(keyIsEventSource);
        var shortened = stage_shortened_capture_source.Files(keyIsEventSource);
        shortened.Single(file => file.Path.EndsWith("OrderIntake.cs", StringComparison.Ordinal)).Text.ShouldNotContain("[global::");

        Generate(qualified);
        var expected = Result.Source;

        Generate(shortened);

        Result.Source.ShouldEqual(expected);
        Result.Source.ShouldContain("slice Translate ReceiveOrders");
        Result.Source.ShouldContain("capture OrderIntake");
        Result.Source.ShouldContain("public event OrderPlaced from \"storefront\"");
        Result.Source.ShouldNotContain("reaction");
        Result.Source.ShouldNotContain("file Sales/Orders/ReceiveOrders/OrderIntake.cs");
        AssertDocument();
    }
}
