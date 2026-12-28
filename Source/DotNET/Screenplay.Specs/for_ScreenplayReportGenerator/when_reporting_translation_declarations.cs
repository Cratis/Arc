// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_reporting_translation_declarations : Specification
{
    const string PublisherFile = stage_publication_source.PublishPath + "OrderShippedPublisher.cs";

    ScreenplayReportGenerationResult _result;

    void Because()
    {
        var project = ReportProjects.WithSourcePaths(Analyzed.Compile(
            [.. stage_publication_specification_source.Files(), .. typed_capture_source.Files(keyIsEventSource: false), .. ReportProjects.LibrarySources()]));
        _result = new ScreenplayReportGenerator().Generate([project], new());
    }

    [Fact]
    public void should_link_the_publication_to_its_printed_projection_and_source()
    {
        var report = _result.Report!.Report!;
        var fact = report.Facts.Single(fact => fact.Id.StartsWith("cratis.arc.screenplay:Projection:", StringComparison.Ordinal) &&
            fact.Evidence.Source?.File?.Path == PublisherFile);
        var omission = report.Omissions.Single(omission => omission.Id == fact.Omission);
        omission.Declaration.ShouldEqual("projection:Library.Shipping.PublishOrderShipped.OrderShippedPublisher");
    }

    [Fact]
    public void should_contribute_a_fact_for_the_publication_specification() =>
        _result.Report!.Report!.Facts.ShouldContain(fact => fact.Id.StartsWith("cratis.arc.screenplay:Specification:", StringComparison.Ordinal) &&
            Uri.UnescapeDataString(fact.Subject).EndsWith(".when_publishing_a_packed_order", StringComparison.Ordinal));

    [Theory]
    [InlineData("capture", "OrderIntake")]
    [InlineData("constraint", "UniqueAuthorName")]
    public void should_list_recovered_declarations_without_a_supported_fact(string kind, string name) =>
        _result.OmittedDeclarations.ShouldContain(new ScreenplayReportOmission(kind, name, ScreenplayReportOmissionReason.UnsupportedDeclaration));
}
