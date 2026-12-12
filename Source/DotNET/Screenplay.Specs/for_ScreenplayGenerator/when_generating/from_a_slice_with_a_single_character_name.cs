// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_slice_with_a_single_character_name : a_generated_document
{
    [Theory]
    [InlineData("S", "S")]
    [InlineData("s", "s")]
    [InlineData("_", "Slice")]
    [InlineData("_2D", "_2D")]
    public void should_emit_and_bind_the_expected_slice_name(string segment, string expectedName)
    {
        var source = $$"""
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;

            namespace Routes.M.F.{{segment}};

            [EventType]
            public record NameChanged(string Name);

            [Command]
            public record ChangeName(string Name)
            {
                public NameChanged Handle() => new(Name);
            }
            """;
        Generate(new ScreenplayOptions { Module = "M", SegmentsToSkip = 1 }, ($"Routes/M/F/{segment}/ChangeName.cs", source));

        AssertDocument();
        Result.Source.Split('\n').Select(line => line.Trim())
            .Single(line => line.StartsWith("slice ", StringComparison.Ordinal)).ShouldEqual($"slice StateChange {expectedName}");
        Bound.Value.Model.Application.Modules.Single().Features.Single().Slices.Single().Name.ShouldEqual(expectedName);
    }
}
