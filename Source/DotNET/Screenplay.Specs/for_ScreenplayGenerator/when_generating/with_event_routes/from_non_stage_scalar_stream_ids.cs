// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_non_stage_scalar_stream_ids : a_generated_document
{
    [Theory]
    [InlineData("Input", "if (!StreamIds.TryInteger", "if (StreamIds.TryInteger")]
    [InlineData("Input", "[\"Key\"]", "[\"Id\"]")]
    [InlineData("Input", "must be between -9007199254740991 and 9007199254740991.", "was invalid.")]
    [InlineData("Text", "if (!StreamIds.TryText(Text_", "if (!StreamIds.TryText(Text_.Trim()")]
    [InlineData("Text", "return OneOf<EventForEventSourceId, ValidationResult>.FromT0", "streamIdPart0 = Id; return OneOf<EventForEventSourceId, ValidationResult>.FromT0")]
    [InlineData("UUID", "StreamIds.Uuid(Key)", "StreamIds.Uuid(Guid.Empty)")]
    [InlineData("UUID", "Routes.GeneratedEventSources", "Routes.OtherGeneratedEventSources")]
    [InlineData("UUID", "value.ToString(\"D\", CultureInfo.InvariantCulture)", "value.ToString(\"N\", CultureInfo.InvariantCulture)")]
    public void should_withhold_the_unproven_route(string name, string rendered, string replacement)
    {
        Generate(StageEventRoutesV8.ScalarSources.Select(source => (source.Path, source.Text.Replace(rendered, replacement, StringComparison.Ordinal))).ToArray());

        AssertPartialDocument();
        var command = Result.Model.Slices.Single(slice => slice.Name == "S").Commands.Single(command => command.Name == name);
        command.Produces.Single().Route.ShouldBeNull();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableCommandRoute).ShouldBeTrue();
    }
}
