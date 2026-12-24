// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Verification;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class with_specification_event_routes : a_generated_document
{
    const string ScenarioName = "WhenRegisteringAndItSucceeds";
    const string StreamId = "synthetic-marked-stream";

    const string MarkedType = """

        [Cratis.Chronicle.Compliance.GDPR.PII]
        public record StreamKey(string Value) : Cratis.Concepts.ConceptAs<string>(Value)
        {
            public static implicit operator StreamKey(string value) => new(value);
            public static implicit operator EventStreamId(StreamKey key) => key.Value;
            public static implicit operator EventStreamType(StreamKey key) => key.Value;
        }
        """;

    const string Scenario = """
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.EventSequences;
        using Library.Authors.Registration;
        using Xunit;

        namespace Library.Authors.Registration.when_registering;

        public class and_it_succeeds
        {
            readonly CommandScenario<RegisterAuthor> _scenario = new();
            readonly EventSourceId _source = new("11111111-1111-1111-1111-111111111111");

            Task Establish() => _scenario.EventScenario.EventSequence.Append(_source, new AuthorRegistered("Prior"),
                eventStreamType: "Transactions", eventStreamId: "October", eventSourceType: "Account");

            Task Because() => _scenario.Execute(new RegisterAuthor("11111111-1111-1111-1111-111111111111", "October", "New"));

            [Fact] Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<AuthorRegistered>(_source, e => e.Name == "New");
        }
        """;

    static string Command => IdentifierSources.With("""
        [Command]
        [EventSourceType("Account")]
        [EventStreamType("Transactions")]
        public record RegisterAuthor([Key] string Id, string Month, string Name) : ICanProvideEventStreamId
        {
            public EventStreamId GetEventStreamId() => Month;
            public AuthorRegistered Handle() => new(Name);
        }
        """);

    [Fact]
    public void should_state_given_and_then_routes_in_authoring_mode()
    {
        GenerateScenario(true, Scenario);

        Result.Source.ShouldContain("given AuthorRegistered");
        Result.Source.ShouldContain("then AuthorRegistered");
        Result.Source.Split("stream Account.Transactions", StringSplitOptions.None).Length.ShouldEqual(4);
        Result.Source.Split("streamId = \"October\"", StringSplitOptions.None).Length.ShouldEqual(3);
        Result.Source.ShouldContain("for \"11111111-1111-1111-1111-111111111111\"");
        AssertAuthoringRoutes();
    }

    [Fact]
    public void should_state_a_routed_scenario_in_default_output()
    {
        GenerateScenario(false, Scenario);

        Result.Source.ShouldContain("specification WhenRegisteringAndItSucceeds");
        Result.Source.ShouldContain("stream Account.Transactions");
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.SpecificationRouteNotRepresentable).ShouldBeFalse();
        AssertDocument();
    }

    [Fact]
    public void should_preserve_the_legacy_route_loss_below_v8()
    {
        GenerateScenario(false, Scenario, cap: SemanticVersion.V7);

        Result.Source.ShouldNotContain("specification WhenRegisteringAndItSucceeds");
        Result.Source.ShouldNotContain("eventsource Account");
        Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.SpecificationRouteNotRepresentable).Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Information);
        AssertDocument();
    }

    [Fact]
    public void should_report_an_unrouted_prior_occurrence_without_emitting_invalid_syntax()
    {
        var scenario = Scenario.Replace(",\n        eventStreamType: \"Transactions\", eventStreamId: \"October\", eventSourceType: \"Account\"", string.Empty, StringComparison.Ordinal);
        GenerateScenario(true, scenario);

        Result.Source.ShouldNotContain("no stream");
        Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.SpecificationRouteNotRepresentable).Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Information);
        AssertAuthoringRoutes();
    }

    [Theory]
    [InlineData("")]
    [InlineData("e\u0301")]
    [InlineData(" October ")]
    public void should_not_guess_a_nonportable_route(string streamId)
    {
        GenerateScenario(true, Scenario.Replace("eventStreamId: \"October\"", $"eventStreamId: \"{streamId}\"", StringComparison.Ordinal));

        Result.Source.ShouldNotContain("specification WhenRegisteringAndItSucceeds");
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind).ShouldBeFalse();
    }

    [Fact]
    public void should_not_key_a_declared_unkeyed_stream_from_a_specification()
    {
        var command = IdentifierSources.With("""
            [Command, EventSourceType("Account"), EventStreamType("Transactions")]
            public record RegisterAuthor([Key] string Id, string Month, string Name)
            {
                public AuthorRegistered Handle() => new(Name);
            }
            """);
        GenerateScenario(true, Scenario, command);

        Result.Source.ShouldNotContain("specification WhenRegisteringAndItSucceeds");
        Result.Source.ShouldContain("eventsource Account");
        Result.Source.ShouldContain("stream Transactions");
        Result.Source.ShouldContain("stream Account.Transactions");
        Result.Source.ShouldNotContain("streamId");
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
        AssertAuthoringRoutes();
    }

    [Fact]
    public void should_not_declare_a_route_from_a_withheld_specification()
    {
        var scenario = Scenario.Replace("eventSourceType: \"Account\"", "eventSourceType: \"Discarded\"", StringComparison.Ordinal)
            .Replace("eventStreamId: \"October\"", "eventStreamId: \" October \"", StringComparison.Ordinal);
        GenerateScenario(true, scenario);

        Result.Source.ShouldNotContain("specification WhenRegisteringAndItSucceeds");
        Result.Source.ShouldNotContain("eventsource Discarded");
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
        AssertAuthoringRoutes();
    }

    public abstract class with_a_marked_stream_id(MarkedScenarioValues? policy) : a_generated_document
    {
        string _scenario;

        void Establish() => _scenario = Scenario.Replace("eventStreamId: \"October\"", $"eventStreamId: (EventStreamId)(StreamKey)\"{StreamId}\"", StringComparison.Ordinal);

        void Because() => Generate(
            new ScreenplayOptions { MarkedScenarioValues = policy },
            (Analyzed.SlicePath, Command + MarkedType),
            ("Library/Feature/Slice/when_registering/and_it_succeeds.cs", _scenario),
            (IntegrationTesting.Path, IntegrationTesting.Source));
    }

    public class leaving_out_the_marked_stream_id() : with_a_marked_stream_id(MarkedScenarioValues.LeaveOut)
    {
        [Fact] void should_leave_out_the_whole_scenario() => Result.Source.ShouldNotContain($"specification {ScenarioName}");
        [Fact] void should_not_state_the_stream_id() => Result.Source.ShouldNotContain(StreamId);
        [Fact] void should_not_report_the_stream_id() => Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(StreamId, StringComparison.Ordinal)).ShouldBeFalse();
        [Fact] void should_report_the_refusal() => Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }

    public abstract class stating_the_marked_stream_id(MarkedScenarioValues? policy) : with_a_marked_stream_id(policy)
    {
        [Fact] public void should_keep_the_scenario() => Result.Source.ShouldContain($"specification {ScenarioName}");
        [Fact] public void should_state_the_stream_id() => Result.Source.ShouldContain($"streamId = \"{StreamId}\"");
    }

    public class keeping_the_marked_stream_id() : stating_the_marked_stream_id(MarkedScenarioValues.Keep);

    public class with_no_marked_stream_id_policy() : stating_the_marked_stream_id(null);

    public abstract class with_a_marked_route_in_the_append(string route, string type, string value) : a_generated_document
    {
        const string AppendScenario = """
            using System.Threading.Tasks;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Testing.EventSequences;
            using Library.Authors.Registration;
            using Xunit;

            namespace Library.Authors.Registration.when_appending;

            public class and_it_succeeds
            {
                readonly EventScenario _scenario = new();
                readonly EventSourceId _source = new("11111111-1111-1111-1111-111111111111");

                async Task Because() => await _scenario.EventSequence.Append(_source, new AuthorRegistered("New"),
                    eventSourceType: "Account", ROUTE);

                [Fact] Task should_append() => _scenario.EventSequence.ShouldHaveAppendedEvent<AuthorRegistered>(_source, e => e.Name == "New");
            }
            """;

        string _scenario;

        void Establish()
        {
            var argument = $"{route}: ({type})(StreamKey)\"{value}\"";
            var stream = route == "eventStreamId" ? $"eventStreamType: \"Transactions\", {argument}" : argument;
            _scenario = AppendScenario.Replace("ROUTE", stream, StringComparison.Ordinal);
        }

        void Because() => Generate(
            new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut },
            (Analyzed.SlicePath, Command + MarkedType),
            ("Library/Feature/Slice/when_appending/and_it_succeeds.cs", _scenario),
            (IntegrationTesting.Path, IntegrationTesting.Source));

        [Fact] public void should_leave_out_the_whole_scenario() => Result.Source.ShouldNotContain("specification WhenAppendingAndItSucceeds");
        [Fact] public void should_not_state_the_route_value() => Result.Source.ShouldNotContain(value);
        [Fact] public void should_not_report_the_route_value() => Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(value, StringComparison.Ordinal)).ShouldBeFalse();
        [Fact] public void should_report_the_marked_route_parameter() => Result.Diagnostics.ShouldContain(diagnostic =>
            diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Message.Contains($"'{route}'", StringComparison.Ordinal));
    }

    public class leaving_out_a_marked_stream_id_in_the_append() : with_a_marked_route_in_the_append("eventStreamId", "EventStreamId", StreamId);

    public class leaving_out_a_marked_stream_type_in_the_append() : with_a_marked_route_in_the_append("eventStreamType", "EventStreamType", "SyntheticPrivateStream");

    void GenerateScenario(bool authoring, string scenario, string? command = null, SemanticVersion? cap = null) => Generate(
        new ScreenplayOptions { AuthoringOnlyConstructs = authoring, MaximumExecutableModelVersion = cap },
        (Analyzed.SlicePath, command ?? Command),
        ("Library/Feature/Slice/when_registering/and_it_succeeds.cs", scenario),
        (IntegrationTesting.Path, IntegrationTesting.Source));

    void AssertAuthoringRoutes()
    {
        RoundTrip.Errors.ShouldBeEmpty();
        RoundTrip.Diagnostics.Where(diagnostic => diagnostic.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Warning).ShouldBeEmpty();
        RoundTrip.IsStable.ShouldBeTrue();
        Bound.Diagnostics.Where(diagnostic => diagnostic.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Error && !ExpectedBindingDiagnostics.IsExpected(diagnostic, true)).ShouldBeEmpty();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind).ShouldBeFalse();
    }
}
