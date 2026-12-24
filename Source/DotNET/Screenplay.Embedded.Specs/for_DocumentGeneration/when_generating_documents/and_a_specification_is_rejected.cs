// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Embedded.Generation;
using Cratis.Arc.Screenplay.Emission;
using Cratis.Arc.Screenplay.Verification;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.when_generating_documents;

public abstract class and_a_specification_is_rejected(string step, string expectedCode) : Specification
{
    const string Fixture = "Invented/EmbeddedZone";
    const string Source = "domain Library\n" +
        "module Library\n" +
        "  feature Authors\n" +
        "    slice StateChange Registration\n" +
        "      event Done\n" +
        "      specification WithAClock\n" +
        $"        the scenario step \"{Fixture}\"\n" +
        "        given clock \"2025-03-02T10:00:00Z\"\n" +
        "        when clock \"2025-03-03T10:00:00Z\"\n" +
        "        then Done";

    IScreenplayEmitter _emitter;
    EmbeddedDocumentGeneration _generation;

    void Establish()
    {
        var source = Source.Replace("the scenario step", step, StringComparison.Ordinal);
        _emitter = Substitute.For<IScreenplayEmitter>();
        _emitter.Emit(Arg.Any<Model.ApplicationModel>(), Arg.Any<ScreenplayOptions>()).Returns(new ScreenplayEmission(source, null!, []));
    }

    void Because() => _generation = new EmbeddedDocumentGenerator(new ApplicationModelAnalyzer(), _emitter, new ScreenplayVerifier())
        .Generate(given.an_application.Build(), given.an_application.Options(), []);

    [Fact] public void should_report_the_error_for_the_assembly_scope() => _generation.Diagnostics.ShouldContain(diagnostic =>
        diagnostic.Code == expectedCode && diagnostic.Location == given.an_application.RootNamespace && diagnostic.Message.Contains("line 7, column 9", StringComparison.Ordinal));
    [Fact] public void should_not_repeat_the_fixture() => _generation.Diagnostics.ShouldNotContain(diagnostic => diagnostic.ToString().Contains(Fixture, StringComparison.Ordinal));

    public class by_the_compiler() : and_a_specification_is_rejected("invented invalid step", ScreenplayDiagnosticCodes.DocumentDidNotCompile);

    public class by_the_binder() : and_a_specification_is_rejected("given time zone", ScreenplayDiagnosticCodes.DocumentDidNotBind);
}
