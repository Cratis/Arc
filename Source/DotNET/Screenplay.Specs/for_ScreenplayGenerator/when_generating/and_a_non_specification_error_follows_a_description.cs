// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class and_a_non_specification_error_follows_a_description : a_printed_document
{
    const string Source = """
        domain Library
        module Library
          feature Authors
            slice StateChange Registration
              description
                ```text
        specification ThisIsOnlyDescriptionText
                ```
              command Register
                calendar "Invented/CommandZone"
        """;

    void Because() => Generate(Source);

    [Fact] void should_forward_the_unmodified_binder_message()
    {
        var error = Verified.BindingDiagnostics.Single(diagnostic => diagnostic.Code == "PLAY0852");
        Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind).Message.ShouldContain(
            $"{error.Code}: '{error.Message}' on line {error.Location.Line}, column {error.Location.Column}", StringComparison.Ordinal);
    }
}
