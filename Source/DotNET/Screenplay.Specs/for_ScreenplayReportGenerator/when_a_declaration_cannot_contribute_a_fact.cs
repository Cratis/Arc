// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_a_declaration_cannot_contribute_a_fact : Specification
{
    [Theory]
    [InlineData("specification", "PublishingAPackedOrder", ScreenplayReportOmissionReason.NoCertainTarget)]
    [InlineData("command", "RegisterAuthor", ScreenplayReportOmissionReason.UnresolvedSubject)]
    public void should_explain_why_the_declaration_has_no_fact(string kind, string name, ScreenplayReportOmissionReason reason)
    {
        var projects = reason == ScreenplayReportOmissionReason.NoCertainTarget
            ? [ReportProjects.For(Analyzed.Compile(stage_publication_specification_source.Files()))]
            : ProjectsSharingASourceTree();
        var result = new ScreenplayReportGenerator().Generate(projects, new());
        result.OmittedDeclarations.ShouldContain(new ScreenplayReportOmission(kind, name, reason));
    }

    static DotNetProjectCompilation[] ProjectsSharingASourceTree()
    {
        var compilation = Analyzed.Compile((Analyzed.SlicePath, LibrarySource.AuthorRegistration));
        return [ReportProjects.For(compilation), ReportProjects.For(compilation.WithAssemblyName("Library.Linked"))];
    }
}
