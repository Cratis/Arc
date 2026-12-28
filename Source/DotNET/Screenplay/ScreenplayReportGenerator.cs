// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Reporting;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Generates a Screenplay document together with the generation report describing that exact document.
/// </summary>
/// <remarks>
/// The text, model and diagnostics are those of <see cref="ScreenplayGenerator"/>. The report comes from the same run,
/// so it can never describe another document than the one handed out.
/// </remarks>
public class ScreenplayReportGenerator
{
    readonly ScreenplayGenerator _generator = new();

    /// <summary>
    /// Generates a Screenplay document and its report from the projects of an application.
    /// </summary>
    /// <param name="projects">The projects to read, which give the report its subjects and source paths.</param>
    /// <param name="options">The <see cref="ScreenplayOptions"/> to generate with.</param>
    /// <returns>The <see cref="ScreenplayReportGenerationResult"/>.</returns>
    public ScreenplayReportGenerationResult Generate(IReadOnlyList<DotNetProjectCompilation> projects, ScreenplayOptions options) =>
        new ScreenplayRunReporter(projects).Report(_generator.Run(projects, options));
}
