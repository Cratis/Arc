// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Emission;
using Cratis.Arc.Screenplay.Model;
using Cratis.Arc.Screenplay.Verification;

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Represents everything one generation went through.
/// </summary>
/// <param name="Analysis">What analysis recovered and reported.</param>
/// <param name="Emission">The last emission, after any admission emitted the document again.</param>
/// <param name="EmittedModel">The model the last emission was made from.</param>
/// <param name="Diagnostics">Everything the generation reports.</param>
internal sealed record ScreenplayGenerationRun(
    ApplicationModelAnalysis Analysis,
    ScreenplayEmission Emission,
    ApplicationModel EmittedModel,
    IReadOnlyList<ScreenplayDiagnostic> Diagnostics)
{
    /// <summary>Gets the verification of the emission, when one was made.</summary>
    public ScreenplayVerification? Verification { get; init; }

    /// <summary>Gets whether the document was refused, so that no text is handed out.</summary>
    public bool IsRefused { get; init; }

    /// <summary>Gets the text handed out, empty when the document was refused.</summary>
    public string Source => IsRefused ? string.Empty : Emission.Source;

    /// <summary>
    /// Gets the generation result handed to the caller.
    /// </summary>
    /// <returns>The <see cref="ScreenplayGenerationResult"/>.</returns>
    public ScreenplayGenerationResult ToResult() => new(Source, Analysis.Model, Diagnostics) { Verification = Verification };
}
