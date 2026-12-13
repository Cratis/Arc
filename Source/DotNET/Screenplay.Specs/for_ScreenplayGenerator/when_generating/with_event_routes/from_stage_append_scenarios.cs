// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_append_scenarios : a_generated_document
{
    static readonly ScreenplayOptions _options = new() { Domain = "M", Module = "M", SegmentsToSkip = 1 };

    [Fact]
    public void should_recover_one_append_when_the_split_assertions_have_the_same_witness()
    {
        GenerateSplit(Split);

        var scenario = Assert.Single(Scenarios());
        var append = Assert.Single(scenario.ThenEvents);
        scenario.When!.EventSource.ShouldBeNull();
        append.EventSource.ShouldBeNull();
        append.Route.ShouldBeNull();
        Assert.IsType<SemanticTextValue>(Assert.Single(append.Values).Value).Value.ShouldEqual("other");
    }

    [Theory]
    [InlineData("@event => true", "@event => @event.Value == \"different\"")]
    [InlineData("Recorded>(_id, @event => true)", "Recorded>(\"different\", @event => true)")]
    [InlineData("static readonly string _id", "static string _id")]
    [InlineData("[Fact] async Task should_have_appended_recorded()", "[Fact(Skip = \"disabled\")] async Task should_have_appended_recorded()")]
    public void should_leave_the_scenario_out_when_the_assertions_do_not_prove_the_same_append(string original, string modified)
    {
        GenerateSplit(Split.Replace(original, modified, StringComparison.Ordinal));

        Scenarios().ShouldBeEmpty();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
    }

    [Fact]
    public void should_recover_indexed_appends_in_order_with_their_asserted_routes()
    {
        GenerateIndexed(Indexed);

        var app = Bound.Value!.Model.Application;
        var slice = app.Modules.Single().Features.Single().Slices.Single();
        var scenario = Assert.Single(slice.Specifications);
        scenario.When!.EventSource.ShouldBeNull();
        scenario.ThenEvents.Select(append => append.EventContract).ShouldEqual(
            new[] { "Booked", "PeriodBooked", "BookRecorded" }.Select(name => slice.Events.Single(@event => @event.Name == name).Id));
        scenario.ThenEvents.All(append => append.EventSource is null).ShouldBeTrue();
        var account = app.EventSources.Single(source => source.Name == "Account");
        scenario.ThenEvents.Select(append => append.Route!.Stream).ShouldEqual(
            new[] { "Notes", "Periods", "Base" }.Select(name => account.Streams.Single(stream => stream.Name == name).Id));
        scenario.ThenEvents[1].Route!.StreamIdParts.Select(part => part.Part).ShouldEqual(["project", "month"]);
    }

    [Theory]
    [InlineData("Count.ShouldEqual(3)", "Count.ShouldEqual(4)")]
    [InlineData("AppendedEvents[1].Event.Context.EventSourceId", "AppendedEvents[0].Event.Context.EventSourceId")]
    public void should_leave_the_scenario_out_when_indexed_facts_do_not_cover_the_appends(string original, string modified)
    {
        GenerateIndexed(Indexed.Replace(original, modified, StringComparison.Ordinal));

        Scenarios().ShouldBeEmpty();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
    }

    void GenerateIndexed(string scenario)
    {
        Generate(_options, [.. StageProductionRoutesV10.Sources,
            ("Routes/ScenarioApi.cs", ScenarioApi),
            ("Routes/M/F/S/when_override.cs", scenario)]);
        AssertPartialDocument();
    }

    void GenerateSplit(string scenario)
    {
        Generate(_options, [.. StageEventRoutesV8.ScalarSources,
            ("Routes/ScenarioApi.cs", ScenarioApi),
            ("Routes/M/F/S/when_positive_literal.cs", scenario)]);
        AssertPartialDocument();
    }

    IEnumerable<SemanticSpecification> Scenarios() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Specifications);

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
            static readonly string _id = "other";
            Cratis.Arc.Testing.Commands.CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new Positive(_id));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] async Task should_have_appended_recorded() => await _scenario.ShouldHaveAppendedEvent<Positive, Recorded>(_id, @event => true);
            [Fact] async Task should_have_appended_recorded_with_value() => await _scenario.ShouldHaveAppendedEvent<Positive, Recorded>(_id, @event => @event.Value == _id);

            public void Dispose() => _scenario.Dispose();
        }
        """;

    const string Indexed = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Routes.EventSources;
        using Routes.GeneratedEventSources;
        using Xunit;

        namespace Routes.M.F.S.when_override;

        /// <summary>
        /// Specifies override.
        /// </summary>
        public class when_override : Specification, IDisposable
        {
            readonly CommandScenario<Book> _scenario = new();
            static readonly string _id = "other";
            static readonly Guid _project = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
            Cratis.Arc.Testing.Commands.CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new Book("a|b%", _project, _id));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] void should_append_exactly_3_events() => _scenario.AppendedEvents.Count.ShouldEqual(3);
            [Fact] void should_have_appended_booked_at_position_1() => (_scenario.AppendedEvents[0].Event.Content is Booked).ShouldBeTrue();
            [Fact] void should_have_appended_booked_at_position_1_from_source() => _scenario.AppendedEvents[0].Event.Context.EventSourceId.ShouldEqual((EventSourceId)_id);
            [Fact] void should_have_appended_booked_at_position_1_on_stream() => (true && _scenario.AppendedEvents[0].Event.Context.EventSourceType == "Account" && _scenario.AppendedEvents[0].Event.Context.EventStreamType == AccountEventSource.Notes && _scenario.AppendedEvents[0].Event.Context.EventStreamId == "a|b%").ShouldBeTrue();
            [Fact] void should_have_appended_period_booked_at_position_2() => (_scenario.AppendedEvents[1].Event.Content is PeriodBooked).ShouldBeTrue();
            [Fact] void should_have_appended_period_booked_at_position_2_from_source() => _scenario.AppendedEvents[1].Event.Context.EventSourceId.ShouldEqual((EventSourceId)_id);
            [Fact] void should_have_appended_period_booked_at_position_2_on_stream() => (true && _scenario.AppendedEvents[1].Event.Context.EventSourceType == "Account" && _scenario.AppendedEvents[1].Event.Context.EventStreamType == AccountEventSource.Periods && _scenario.AppendedEvents[1].Event.Context.EventStreamId == StreamIds.Composite(StreamIds.Uuid(_project), "a|b%")).ShouldBeTrue();
            [Fact] void should_have_appended_book_recorded_at_position_3() => (_scenario.AppendedEvents[2].Event.Content is BookRecorded).ShouldBeTrue();
            [Fact] void should_have_appended_book_recorded_at_position_3_from_source() => _scenario.AppendedEvents[2].Event.Context.EventSourceId.ShouldEqual((EventSourceId)_id);
            [Fact] void should_have_appended_book_recorded_at_position_3_on_stream() => (true && _scenario.AppendedEvents[2].Event.Context.EventSourceType == "Account" && _scenario.AppendedEvents[2].Event.Context.EventStreamType == AccountEventSource.Base && _scenario.AppendedEvents[2].Event.Context.EventStreamId == "a|b%").ShouldBeTrue();

            /// <inheritdoc/>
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
}
