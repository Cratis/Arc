// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_a_report_has_machine_specific_source_details : Specification
{
    const string MachineMarker = "posix-only-trial-folder";
    const string WindowsMarker = "windows-only-trial-folder";
    static readonly string _machineRoot = Path.GetFullPath(MachineMarker);
    ScreenplayReportGenerationResult _result;

    void Because()
    {
        var compilation = Analyzed.Project("Library", [], Sources());
        _result = new ScreenplayReportGenerator().Generate([ReportProjects.WithSourcePaths(compilation, _machineRoot)], new());
    }

    [Fact]
    void should_not_serialize_machine_paths_even_when_a_diagnostic_contains_one()
    {
        _result.Generation.Diagnostics.Select(diagnostic => diagnostic.Message).ShouldContain(message =>
            message.Contains(WindowsMarker, StringComparison.Ordinal));
        var result = _result.Report!;
        var text = Encoding.UTF8.GetString(result.CanonicalBytes.AsSpan());
        text.ShouldContain(ScreenplayDiagnosticCodes.SourceDidNotCompile);
        text.ShouldContain("Authors/Registration/Registration.cs");
        text.ShouldNotContain(MachineMarker);
        text.ShouldNotContain(WindowsMarker);
        result.Presentation.Any(message =>
            message.Message.Contains(MachineMarker, StringComparison.Ordinal) ||
            message.Message.Contains(WindowsMarker, StringComparison.Ordinal)).ShouldBeFalse();
    }

    static (string Path, string Text)[] Sources() =>
    [
        .. ReportProjects.LibrarySources().Select(file => ($"{_machineRoot}/{file.Path}", file.Text)),
        ($"{_machineRoot}/Broken.cs", $"""#error {_machineRoot}/other.cs C:\{WindowsMarker}\other.cs""")
    ];
}
