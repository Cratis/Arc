// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_a_return_value : a_generated_document
{
    const string Command = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Compliance.GDPR;
        namespace Library.Authors.Registration;
        public record Response([property: PII] string Name);
        [Command] public record EchoName(string Name)
        {
            public Response Handle() => new(Name);
        }
        """;

    const string Testing = """
        using System.Threading.Tasks;
        using Cratis.Arc.Commands;
        namespace Cratis.Arc.Testing.Commands;
        public class CommandScenario<TCommand>
        {
            public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());
        }
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Commands;
        using Cratis.Arc.Testing.Commands;
        using Xunit;
        namespace Library.Authors.Registration.when_echoing;
        public class and_a_name_is_supplied
        {
            readonly CommandScenario<EchoName> _scenario = new();
            CommandResult _result = null!;
            async Task Because() => _result = await _scenario.Execute(new EchoName("ordinary"));
            [Fact] void should_echo_name() => Assert.Equal("invented-response", ((CommandResult<Response>)_result).Response!.Name);
        }
        """;

    void Because() => Generate(
        new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut },
        (Analyzed.SlicePath, Command),
        ("Library/Testing/Scenario.cs", Testing),
        ("Library/Authors/Registration/when_echoing/and_a_name_is_supplied.cs", Scenario));

    [Fact] void should_leave_out_the_whole_scenario() => Result.Source.ShouldNotContain("specification WhenEchoingAndANameIsSupplied");
    [Fact] void should_not_state_the_marked_value() => Result.Source.ShouldNotContain("invented-response");
    [Fact] void should_report_the_marked_property() => Result.Diagnostics.ShouldContain(diagnostic =>
        diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Message.Contains("Response.Name", StringComparison.Ordinal));
    [Fact] void should_not_repeat_the_marked_value() => Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains("invented-response", StringComparison.Ordinal));
}
