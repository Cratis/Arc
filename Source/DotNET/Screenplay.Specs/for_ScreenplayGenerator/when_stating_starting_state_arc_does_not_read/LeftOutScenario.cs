// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

/// <summary>Checks what the generator reports instead of emitting an incomplete scenario.</summary>
internal static class LeftOutScenario
{
    /// <summary>Checks that the document has no scenario and reports its unread call without its values.</summary>
    /// <param name="sources">The application and specification source.</param>
    /// <param name="call">The name of the unread call.</param>
    /// <returns>The diagnostic, for cases that also check where the call is.</returns>
    public static ScreenplayDiagnostic Assert((string Path, string Text)[] sources, string call)
    {
        var result = Generate(sources);

        result.Model.Slices.SelectMany(_ => _.Specifications).ShouldBeEmpty();
        var diagnostic = Xunit.Assert.Single(result.Diagnostics);
        diagnostic.Code.ShouldEqual(ScreenplayDiagnosticCodes.UnreadableSpecification);
        diagnostic.Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Warning);
        diagnostic.Message.ShouldContain($"'{call}'");
        diagnostic.Message.ShouldNotContain(StartingStateScenarios.FixtureValue);
        return diagnostic;
    }

    /// <summary>Generates the document from source that binds against the scenario surface.</summary>
    /// <param name="sources">The source files to analyze.</param>
    /// <returns>The document, model and diagnostics.</returns>
    public static ScreenplayGenerationResult Generate((string Path, string Text)[] sources)
    {
        var compilation = Analyzed.Compile(sources);
        Analyzed.ErrorsIn(compilation).ShouldBeEmpty();
        return new ScreenplayGenerator().Generate(compilation, new ScreenplayOptions());
    }
}
