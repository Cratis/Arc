// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_rendered_command_failures : for_ScreenplayGenerator.given.a_generated_document
{
    const string Slice = """
        using Cratis.Arc.Authorization;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Concepts;

        namespace Library.Accounts.Records.Record;

        public record Key(long Value) : ConceptAs<long>(Value);

        [Command]
        public record Input(string Id, Key Key) : ICanProvideEventSourceId
        {
            public EventSourceId GetEventSourceId() => Id;
            public Recorded Handle() => new("value");
        }

        [Command]
        [Authorize(Roles = "Accountant")]
        public record Guarded(string Id, string Text) : ICanProvideEventSourceId
        {
            public EventSourceId GetEventSourceId() => Id;
            public Recorded Handle() => new(Text);
        }

        [EventType]
        public record Recorded(string Text);
        """;

    const string Imports = """
        using System;
        using System.Linq;
        using System.Security.Claims;
        using System.Threading.Tasks;
        using Cratis.Arc.Authorization;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Commands;
        using Cratis.Arc.Http;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Library.GeneratedPolicies;
        using Xunit;
        """;

    const string Support = """
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Cratis.Arc.Commands;
        using Cratis.Arc.Testing.Commands;
        using Microsoft.Extensions.DependencyInjection;

        namespace Cratis.Arc.Testing.Commands
        {
            public class CommandScenario<TCommand>
            {
                public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());
                public IServiceCollection Services => null!;
                public void Dispose() { }
            }
        }

        namespace Library.GeneratedPolicies
        {
            public static class Registration
            {
                public static void Register(IServiceCollection services) { }
            }
        }

        namespace Cratis.Arc.Testing.Commands
        {
            public static class CommandResultShouldExtensions
            {
                public static void ShouldNotBeSuccessful(this CommandResult result) { }
                public static void ShouldHaveValidationErrors(this CommandResult result) { }
            }
        }

        namespace Cratis.Arc.Chronicle.Testing.Commands
        {
            public record AppendResult(CommandResult Result);

            public static class CommandScenarioChronicleExtensions
            {
                extension<TCommand>(CommandScenario<TCommand> scenario)
                {
                    public IReadOnlyList<AppendResult> AppendedEvents => [];
                }
            }
        }
        """;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_recover_the_asserted_outcome_and_scoped_caller(bool denied)
    {
        GenerateScenario("Guarded", denied);
        AssertDocument();
        var specification = Specifications().Single();
        specification.Name.ShouldEqual("failure");
        specification.GivenCaller!.Authenticated.ShouldBeTrue();
        specification.GivenCaller.Roles.SequenceEqual(denied ? [] : ["Accountant"]).ShouldBeTrue();
        specification.ThenDenied.ShouldEqual(denied);
        specification.ThenErrors.Select(error => error.Message).SequenceEqual(denied ? [] : ["Text is required."]).ShouldBeTrue();
    }

    [Fact]
    void should_recover_the_rejected_integral_value_and_the_first_message()
    {
        GenerateScenario("Input", denied: false);
        AssertDocument();
        var specification = Specifications().Single();
        var number = specification.When!.Values.Select(value => value.Value).OfType<SemanticNumberValue>().Single();
        number.Value.ShouldEqual(9007199254740992m);
        specification.ThenErrors.Single().Message.ShouldEqual("Text is required.");
    }

    [Theory]
    [InlineData("entry.Result.IsSuccess", "entry.Result.IsAuthorized")]
    [InlineData("_result.IsAuthorized.ShouldBeFalse()", "_result.IsValid.ShouldBeFalse()")]
    public void should_not_recover_an_unproved_failure(string original, string replacement)
    {
        GenerateScenario("Guarded", denied: true, original, replacement);
        AssertDocument();
        Specifications().ShouldBeEmpty();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldEqual(1);
    }

    [Theory]
    [InlineData("9007199254740993L")]
    [InlineData("9223372036854775807L")]
    public void should_not_recover_a_rejected_value_that_would_round(string value)
    {
        GenerateScenario("Input", denied: false, "9007199254740992L", value);
        AssertDocument();
        Specifications().ShouldBeEmpty();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldEqual(1);
    }

    IEnumerable<SemanticSpecification> Specifications() =>
        Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices).SelectMany(slice => slice.Specifications);

    void GenerateScenario(string command, bool denied, string? original = null, string? replacement = null)
    {
        var establish = command == "Input" ? string.Empty : """
            void Establish()
            {
                Registration.Register(_scenario.Services);
                _givenEventCount = _scenario.AppendedEvents.Count(entry => entry.Result.IsSuccess);
            }
            """;
        var execute = command == "Input"
            ? "=> _result = await _scenario.Execute(new Input(\"other\", new Key(9007199254740992L)));"
            : $$"""
                {
                    var principal = new ClaimsPrincipal(new ClaimsIdentity([{{(denied ? "" : "new Claim(ClaimTypes.Role, \"Accountant\")")}}], "Screenplay"));
                    var principalOverride = new CurrentPrincipalAccessor(new HttpRequestContextAccessor());
                    using var scope = principalOverride.BeginScope(principal);
                    _result = await _scenario.Execute(new Guarded("other", ""));
                }
                """;
        var facts = denied
            ? "[Fact] void should_be_denied() => _result.IsAuthorized.ShouldBeFalse();"
            : """
                [Fact] void should_not_succeed() => _result.ShouldNotBeSuccessful();
                [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
                [Fact] void should_report_the_expected_first_error() => _result.ValidationResults.First().Message.ShouldEqual("Text is required.");
                """;
        var scenario = $$"""
            {{Imports}}
            namespace Library.Accounts.Records.Record.when_failure;
            public class when_failure : Specification, IDisposable
            {
                readonly CommandScenario<{{command}}> _scenario = new();
                CommandResult _result = null!;
                int _givenEventCount = 0;
                {{establish}}
                async Task Because() {{execute}}
                {{facts}}
                [Fact] void should_not_append_events() => _scenario.AppendedEvents.Count(entry => entry.Result.IsSuccess).ShouldEqual(_givenEventCount);
                public void Dispose() => _scenario.Dispose();
            }
            """;
        Generate(new ScreenplayOptions { Domain = "Accounts", Module = "Accounts", SegmentsToSkip = 1, AuthoringOnlyConstructs = true },
            ("Library/Accounts/Records/Record/Slice.cs", Slice),
            ("Library/Accounts/Records/Record/when_failure.cs", original is null ? scenario : scenario.Replace(original, replacement, StringComparison.Ordinal)),
            ("Library/Support.cs", Support));
    }
}
