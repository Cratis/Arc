// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Embedded.Build;

/// <summary>
/// Reports compiler and Screenplay diagnostics without changing their severity.
/// </summary>
/// <param name="log">The MSBuild task logger.</param>
public class BuildDiagnosticReporter(TaskLoggingHelper log)
{
    /// <summary>
    /// Gets what is needed to report a source generator diagnostic again, when it is a warning.
    /// </summary>
    /// <param name="diagnostic">The compiler diagnostic.</param>
    /// <param name="warning">The remembered form, when the diagnostic is a warning.</param>
    /// <returns>True when the diagnostic is a warning, false otherwise.</returns>
    public static bool TryRemember(Diagnostic diagnostic, out ReplayableWarning warning)
    {
        warning = null!;
        if (diagnostic.Severity != DiagnosticSeverity.Warning)
        {
            return false;
        }

        var span = diagnostic.Location.GetMappedLineSpan();
        warning = new(diagnostic.Id, span.Path ?? string.Empty, span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture));

        return true;
    }

    /// <summary>
    /// Gets what is needed to report a Screenplay diagnostic again, when it is a warning.
    /// </summary>
    /// <param name="diagnostic">The Screenplay diagnostic.</param>
    /// <param name="warning">The remembered form, when the diagnostic is a warning.</param>
    /// <returns>True when the diagnostic is a warning, false otherwise.</returns>
    public static bool TryRemember(ScreenplayDiagnostic diagnostic, out ReplayableWarning warning)
    {
        warning = null!;
        if (diagnostic.Severity != ScreenplayDiagnosticSeverity.Warning)
        {
            return false;
        }

        var message = diagnostic.Location is null ? diagnostic.Message : $"{diagnostic.Message} ({diagnostic.Location})";
        warning = new(diagnostic.Code, string.Empty, 0, 0, message);

        return true;
    }

    /// <summary>
    /// Reports a diagnostic from running the application's source generators.
    /// </summary>
    /// <param name="diagnostic">The compiler diagnostic.</param>
    public void Report(Diagnostic diagnostic)
    {
        var span = diagnostic.Location.GetMappedLineSpan();
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        var line = span.StartLinePosition.Line + 1;
        var column = span.StartLinePosition.Character + 1;
        switch (diagnostic.Severity)
        {
            case DiagnosticSeverity.Error:
                log.LogError(null, diagnostic.Id, null, span.Path, line, column, 0, 0, "{0}", message);
                break;
            case DiagnosticSeverity.Warning:
                log.LogWarning(null, diagnostic.Id, null, span.Path, line, column, 0, 0, "{0}", message);
                break;
            default:
                log.LogMessage(MessageImportance.Normal, "{0}: {1}", diagnostic.Id, message);
                break;
        }
    }

    /// <summary>
    /// Reports a warning remembered from an earlier generation exactly as that generation reported it.
    /// </summary>
    /// <param name="warning">The remembered warning.</param>
    public void Report(ReplayableWarning warning) =>
        log.LogWarning(null, warning.Code, null, warning.File.Length == 0 ? null : warning.File, warning.Line, warning.Column, 0, 0, "{0}", warning.Message);

    /// <summary>
    /// Reports a diagnostic from recovering, emitting, or compiling the documents.
    /// </summary>
    /// <param name="diagnostic">The Screenplay diagnostic.</param>
    public void Report(ScreenplayDiagnostic diagnostic)
    {
        var message = diagnostic.Location is null ? diagnostic.Message : $"{diagnostic.Message} ({diagnostic.Location})";
        switch (diagnostic.Severity)
        {
            case ScreenplayDiagnosticSeverity.Error:
                log.LogError(null, diagnostic.Code, null, null, 0, 0, 0, 0, "{0}", message);
                break;
            case ScreenplayDiagnosticSeverity.Warning:
                log.LogWarning(null, diagnostic.Code, null, null, 0, 0, 0, 0, "{0}", message);
                break;
            default:
                log.LogMessage(MessageImportance.Normal, "{0}: {1}", diagnostic.Code, message);
                break;
        }
    }
}
