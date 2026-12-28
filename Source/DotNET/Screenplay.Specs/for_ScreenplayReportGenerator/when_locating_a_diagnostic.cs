// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Arc.Screenplay.Reporting;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_locating_a_diagnostic : Specification
{
    const string Path = "Library/Authors/Registration/Registration.cs";
    SourceDeclarations _declarations;

    void Establish() => _declarations = new([ReportProjects.WithSourcePaths(Analyzed.Compile(ReportProjects.LibrarySources()))]);

    [Fact] void should_point_at_the_line_of_an_authored_file()
    {
        var range = _declarations.DiagnosticRangeOf($"{Path}:3")!;
        range.Path.ShouldEqual(Path);
        range.StartLine.ShouldEqual(3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Library.Authors.Registration")]
    [InlineData($"{Path}:0")]
    [InlineData($"{Path}:100000")]
    [InlineData("/elsewhere/Registration.cs:3")]
    public void should_not_point_anywhere_without_an_authored_line(string? location) =>
        _declarations.DiagnosticRangeOf(location).ShouldBeNull();
}
