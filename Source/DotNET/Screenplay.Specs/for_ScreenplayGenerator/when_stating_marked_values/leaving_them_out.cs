// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class leaving_them_out : a_generated_document
{
    static readonly ScreenplayOptions _options = new() { MarkedScenarioValues = MarkedScenarioValues.LeaveOut };

    [Theory]
    [InlineData(Pii, "string", "\"" + Text + "\"", Text)]
    [InlineData(Encrypted, "int", "471123", "471123")]
    [InlineData(NotAudited, "string", "\"" + Text + "\"", Text)]
    public void should_leave_out_a_command_stating_a_marked_property(string mark, string type, string expression, string value)
    {
        Generate(_options, Command(type, expression, mark));

        AssertOmitted(Name, "RegisterProject.Value", value);
    }

    [Theory]
    [InlineData("[" + Pii + "] public record Label(Guid Value) : ConceptAs<Guid>(Value);")]
    [InlineData("public record Label(Guid Input) : BaseLabel(Input); public record BaseLabel([property: " + Pii + "] Guid Raw) : ConceptAs<Guid>(Raw);")]
    [InlineData("public record Label(Guid Value) : ConceptAs<Guid>(Value) { [" + Pii + "] public Guid Other { get; init; } = Value; }")]
    public void should_leave_out_a_value_that_passes_through_a_marked_type(string declarations)
    {
        Generate(_options, Command("Label", $"new Label({Parse})", declarations: declarations));

        AssertOmitted(Name, "RegisterProject.Value", Uuid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_leave_out_a_marked_event_value(bool isExpected)
    {
        const string Given = "void Establish() => _scenario.Given.ForEventSource(\"project\").Events(new ProjectRegistered(VALUE));";
        var files = Command(
            "string",
            $"\"{Text}\"",
            eventMark: Pii,
            assertion: isExpected ? EventAssertion : null,
            given: isExpected ? null : Given,
            action: "new RegisterProject(\"project\", \"ordinary\")");
        Generate(_options, files);

        AssertOmitted(Name, "ProjectRegistered.Value", Text);
    }

    [Theory]
    [InlineData("ProjectId ProjectId", "projectId", Uuid)]
    [InlineData("ProjectName Name", "ProjectOverview.Name", "invented-result")]
    public void should_leave_out_a_query_with_a_marked_argument_or_result(string property, string name, string value)
    {
        var files = Query(property).Select(file => (file.Path, file.Text.Replace("\"Screenplay\"", "\"invented-result\"", StringComparison.Ordinal))).ToArray();
        Generate(_options with { Module = "Projects", SegmentsToSkip = 1 }, files);

        AssertOmitted(QueryName, name, value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_leave_out_a_marked_event_source(bool held)
    {
        const string Declaration = "public record OwnerId([property: " + Pii + "] Guid Raw) : EventSourceId<Guid>(Raw);";
        var source = held ? "_id" : $"new OwnerId({Parse})";
        var field = held ? $"static readonly OwnerId _id = new OwnerId({Parse});" : string.Empty;
        var given = $"{field} void Establish() => _scenario.Given.ForEventSource({source}).Events(new ProjectRegistered(\"ordinary\"));";
        Generate(_options, Command("string", "\"ordinary\"", declarations: Declaration, given: given));

        AssertOmitted(Name, "RegisterProject.Id", Uuid);
    }

    public class with_a_rendered_publication : a_generated_document
    {
        (string Path, string Text)[] _files;

        void Establish() => _files = stage_publication_specification_source.Files().Select(file =>
            (file.Path, file.Text.Replace("string Carrier)", $"{Mark(Pii)}string Carrier)", StringComparison.Ordinal))).ToArray();

        void Because() => Generate(_options, _files);

        [Fact] void should_leave_out_the_scenario() => Result.Source.ShouldNotContain("specification WhenPublishingAPackedOrder");
        [Fact] void should_not_state_the_marked_value() => Result.Source.ShouldNotContain("DHL", StringComparison.OrdinalIgnoreCase);
        [Fact] void should_report_the_refusal() => Result.Diagnostics.ShouldContain(diagnostic =>
            diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("OrderPacked.Carrier", StringComparison.Ordinal) &&
            diagnostic.Message.Contains("marked as personal or secret data", StringComparison.Ordinal));
        [Fact] void should_not_repeat_the_marked_value_in_diagnostics() => Result.Diagnostics.ShouldNotContain(diagnostic =>
            diagnostic.Message.Contains("DHL", StringComparison.OrdinalIgnoreCase));
    }

    void AssertOmitted(string scenario, string property, string value)
    {
        Result.Source.ShouldNotContain($"specification {scenario}");
        Result.Source.Contains(value, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains(property, StringComparison.Ordinal) && diagnostic.Message.Contains("marked as personal or secret data", StringComparison.Ordinal));
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(value, StringComparison.OrdinalIgnoreCase));
    }
}
