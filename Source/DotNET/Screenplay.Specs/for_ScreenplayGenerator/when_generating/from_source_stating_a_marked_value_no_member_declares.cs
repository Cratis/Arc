// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

/// <summary>
/// A diagnostic ends up in build logs, so it names the marked property it could not state a value for and never the
/// value.
/// </summary>
public class from_source_stating_a_marked_value_no_member_declares : Specification
{
    const string Slice = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Compliance.GDPR;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;

        namespace Library.Members.Health;

        public enum Diagnosis
        {
            None = 0,
            Asthma = 1
        }

        [EventType]
        public record DiagnosisRecorded([property: PII] Diagnosis Diagnosis);

        [Command]
        public record RecordDiagnosis([property: Key] string Member, [property: PII] Diagnosis Diagnosis)
        {
            public DiagnosisRecorded Handle() => new(Diagnosis);
        }
        """;

    const string CommandScenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Library.Members.Health;
        using Xunit;

        namespace Library.Members.Health.when_recording;

        public class and_the_diagnosis_is_unknown
        {
            readonly CommandScenario<RecordDiagnosis> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RecordDiagnosis("member", (Diagnosis)4711));

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
        }
        """;

    const string EventScenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Library.Members.Health;
        using Xunit;

        namespace Library.Members.Health.when_recording;

        public class and_an_unknown_diagnosis_is_recorded
        {
            readonly CommandScenario<RecordDiagnosis> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RecordDiagnosis("member", Diagnosis.Asthma));

            [Fact] Task should_record_it() => _scenario.EventSequence.ShouldHaveAppendedEvent<DiagnosisRecorded>("member", _ => _.Diagnosis == (Diagnosis)4711);
        }
        """;

    static readonly (string Path, string Source)[] _sources =
    [
        ("Library/Members/Health/Health.cs", Slice),
        ("Library/Members/Health/when_recording/and_the_diagnosis_is_unknown.cs", CommandScenario),
        ("Library/Members/Health/when_recording/and_an_unknown_diagnosis_is_recorded.cs", EventScenario),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ];

    ScreenplayGenerationResult _result;

    void Because() => _result = new ScreenplayGenerator().Generate(Analyzed.Compile(_sources), new ScreenplayOptions());

    [Fact] void should_compile_the_source_it_analyzed() => Analyzed.ErrorsIn(_sources).ShouldBeEmpty();
    [Fact] void should_name_the_command_property() => Omissions().Any(_ => _.Contains("'RecordDiagnosis.Diagnosis' as a value marked as personal or secret data", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_name_the_expected_event_property() => Omissions().Any(_ => _.Contains("'DiagnosisRecorded.Diagnosis' as a value marked as personal or secret data", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_repeat_the_value_in_any_diagnostic() => _result.Diagnostics.Any(_ => _.Message.Contains("4711", StringComparison.Ordinal)).ShouldBeFalse();
    [Fact] void should_not_write_the_value_to_the_document() => _result.Source.Contains("4711", StringComparison.Ordinal).ShouldBeFalse();

    IEnumerable<string> Omissions() =>
        _result.Diagnostics.Where(_ => _.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).Select(_ => _.Message);
}
