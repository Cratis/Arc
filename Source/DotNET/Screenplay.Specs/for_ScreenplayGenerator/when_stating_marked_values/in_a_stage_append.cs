// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_a_stage_append : a_generated_document
{
    const string Split = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Xunit;

        namespace Routes.M.F.S.when_positive_literal;

        public class when_positive_literal : Specification, IDisposable
        {
            readonly CommandScenario<Positive> _scenario = new();
            static readonly string _id = "invented-append-value";
            Cratis.Arc.Testing.Commands.CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new Positive(_id));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] async Task should_have_appended_recorded() => await _scenario.ShouldHaveAppendedEvent<Positive, Recorded>(_id, @event => true);
            [Fact] async Task should_have_appended_recorded_with_value() => await _scenario.ShouldHaveAppendedEvent<Positive, Recorded>(_id, @event => @event.Value == _id);

            public void Dispose() => _scenario.Dispose();
        }
        """;

    const string ScenarioApi = """
        using System.Threading.Tasks;

        namespace Cratis.Arc.Testing.Commands
        {
            public class CommandScenario<TCommand> : IDisposable
            {
                public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());
                public void Dispose() { }
            }

            public class CommandResult;

            public static class CommandResultShouldExtensions
            {
                public static void ShouldBeSuccessful(this CommandResult result) { }
            }
        }

        namespace Cratis.Arc.Chronicle.Testing.Commands
        {
            public static class CommandScenarioChronicleAssertionExtensions
            {
                public static Task ShouldHaveAppendedEvent<TCommand, TEvent>(this Cratis.Arc.Testing.Commands.CommandScenario<TCommand> scenario, EventSourceId eventSourceId, Func<TEvent, bool> predicate) => Task.CompletedTask;
            }

            public static class CommandScenarioChronicleExtensions
            {
                extension<TCommand>(Cratis.Arc.Testing.Commands.CommandScenario<TCommand> scenario)
                {
                    public System.Collections.Generic.IReadOnlyList<AppendedEventWithResult> AppendedEvents => [];
                }
            }
        }
        """;

    [Fact]
    void should_leave_out_the_scenario_if_the_append_stated_a_marked_value()
    {
        var sources = StageEventRoutesV8.ScalarSources.Select(file =>
            (file.Path, file.Text.Replace("record Recorded(string Value)", $"record Recorded({Mark(Pii)}string Value)", StringComparison.Ordinal)));
        Generate(
            new ScreenplayOptions { Domain = "M", Module = "M", SegmentsToSkip = 1, MarkedScenarioValues = MarkedScenarioValues.LeaveOut },
            [.. sources, ("Routes/ScenarioApi.cs", ScenarioApi), ("Routes/M/F/S/when_positive_literal.cs", Split)]);

        Result.Source.ShouldNotContain("specification WhenPositiveLiteral");
        Result.Source.ShouldNotContain("invented-append-value");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("Recorded.Value", StringComparison.Ordinal));
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains("invented-append-value", StringComparison.Ordinal));
    }
}
