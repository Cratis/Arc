// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_reporting_library_declarations : Specification
{
    const string Registration = "Library/Authors/Registration/Registration.cs";
    const string Listing = "Library/Authors/Listing/Listing.cs";
    const string Composite = "Library/Authors/Listing/Contact.cs";
    const string CompositeSource = """
        using Cratis.Arc.Commands.ModelBound;

        namespace Library.Authors.Listing;

        public record Contact(string Email);

        [Command]
        public record SaveContact(Contact Contact)
        {
            public void Handle() { }
        }
        """;

    ScreenplayReportGenerationResult _result;
    PrintedDocumentReport Report => _result.Report!.Report!;

    void Because()
    {
        var project = ReportProjects.WithSourcePaths(Analyzed.Compile(
            [.. ReportProjects.LibrarySources(), .. RenderedEnumCommandSources.Sources(), (Composite, CompositeSource)]));
        _result = new ScreenplayReportGenerator().Generate([project], new());
    }

    [Theory]
    [InlineData("Command", "/Library.Authors.Registration.RegisterAuthor", "command:Library.Authors.Registration.RegisterAuthor", Registration)]
    [InlineData("Event", "/Library.Authors.Registration.AuthorRegistered", "event:Library.Authors.Registration.AuthorRegistered", Registration)]
    [InlineData("Query", "AllAuthors", "query:Library.Authors.Listing.AllAuthors", Listing)]
    [InlineData("ReadModel", "/Library.Authors.Listing.Author", "readModel:Library.Authors.Listing.Author", Listing)]
    [InlineData("Specification", ".when_draft_status", "specification:Library.EnumMemberNumbersCorpusV12.Invoices.Lifecycle.Record.DraftStatus", "Library/Invoices/Lifecycle/Record/when_draft_status.cs")]
    [InlineData("Concept", "/Library.Authors.Registration.AuthorName", "concept:AuthorName", Registration)]
    [InlineData("CompositeType", "/Library.Authors.Listing.Contact", "type:Contact", Composite)]
    public void should_link_each_fact_to_its_printed_declaration_and_source_file(string kind, string subjectName, string meaning, string path)
    {
        var fact = FactFor(kind, subjectName);
        (Report.Meaning.Single(entry => entry.Id == fact.Meaning).Id, fact.Evidence.Source?.File?.Path)
            .ShouldEqual((meaning, path));
    }

    [Fact]
    public void should_link_the_projection_to_the_omission_for_its_printed_declaration()
    {
        var fact = FactFor("Projection", "/Library.Authors.Listing.AuthorProjection");
        var omission = Report.Omissions.Single(entry => entry.Id == fact.Omission);
        (fact.Meaning, omission.Declaration, omission.Part).ShouldEqual((null, "projection:Library.Authors.Listing.AuthorProjection", null));
    }

    [Fact]
    public void should_report_the_reactor_as_an_unsupported_declaration() => _result.OmittedDeclarations.ShouldContain(
        new ScreenplayReportOmission("reactor", "ReservationNotifier", ScreenplayReportOmissionReason.UnsupportedDeclaration));

    GenerationReportFact FactFor(string kind, string subjectName) => Report.Facts.Single(fact =>
        fact.Id.StartsWith($"cratis.arc.screenplay:{kind}:", StringComparison.Ordinal) && Uri.UnescapeDataString(fact.Subject).Contains(subjectName, StringComparison.Ordinal));
}
