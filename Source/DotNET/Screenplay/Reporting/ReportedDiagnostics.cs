// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Converts the diagnostics of a run into those of a report.
/// </summary>
/// <remarks>
/// They name no facts, since a location says where something happened rather than which declaration it happened to.
/// </remarks>
internal static class ReportedDiagnostics
{
    /// <summary>
    /// Converts the diagnostics of a run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="declarations">The source authority used for portable positions.</param>
    /// <returns>The diagnostics with the stage that reported each.</returns>
    public static IEnumerable<PrintedDocumentDiagnostic> From(ScreenplayGenerationRun run, SourceDeclarations declarations)
    {
        var analyzed = run.Analysis.Diagnostics.ToHashSet();
        var emitted = run.Emission.Diagnostics.ToHashSet();

        return run.Diagnostics.Select(diagnostic => new PrintedDocumentDiagnostic
        {
            Diagnostic = new()
            {
                Code = diagnostic.Code,
                Severity = SeverityOf(diagnostic.Severity),
                Outcome = DiagnosticOutcomes.For(diagnostic.Code),
                Message = PortableMessage(diagnostic.Message),
                Source = declarations.DiagnosticRangeOf(diagnostic.Location)
            },
            Stage = StageOf(diagnostic, analyzed, emitted)
        });
    }

    /// <summary>
    /// Leaves out free-form diagnostic details that may include a machine path, regardless of the host OS.
    /// </summary>
    /// <param name="message">The original compiler or author diagnostic text.</param>
    /// <returns>The message when safe, or a reference to the original generation diagnostics.</returns>
    static string PortableMessage(string message) => HasPathMarker(message)
        ? "Diagnostic details may contain a file path; see the generation diagnostics."
        : message;

    static bool HasPathMarker(string message)
    {
        if (message.AsSpan().ContainsAny('/', '\\'))
        {
            return true;
        }

        for (var index = 1; index < message.Length; index++)
        {
            if (message[index] == ':' && char.IsAsciiLetter(message[index - 1]) &&
                (index == 1 || !char.IsLetterOrDigit(message[index - 2])))
            {
                return true;
            }
        }

        return false;
    }

    static GenerationReportStage StageOf(ScreenplayDiagnostic diagnostic, HashSet<ScreenplayDiagnostic> analyzed, HashSet<ScreenplayDiagnostic> emitted)
    {
        if (analyzed.Contains(diagnostic))
        {
            return GenerationReportStage.Execution;
        }

        return emitted.Contains(diagnostic) ? GenerationReportStage.Lowering : GenerationReportStage.Verification;
    }

    static GenerationDiagnosticSeverity SeverityOf(ScreenplayDiagnosticSeverity severity) => severity switch
    {
        ScreenplayDiagnosticSeverity.Information => GenerationDiagnosticSeverity.Information,
        ScreenplayDiagnosticSeverity.Warning => GenerationDiagnosticSeverity.Warning,
        ScreenplayDiagnosticSeverity.Error => GenerationDiagnosticSeverity.Error,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "The severity has no counterpart in a report")
    };
}
