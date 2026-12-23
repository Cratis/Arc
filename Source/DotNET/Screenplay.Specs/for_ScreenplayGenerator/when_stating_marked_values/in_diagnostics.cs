// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_diagnostics : a_reacting_application
{
    const string Reactor = """
        public class Welcomer : IReactor
        {
            public AuthorWelcomed Welcome(AuthorRegistered @event) => new(@event.Name, "Welcome");
        }
        """;

    const string MarkedValue = "test-personal-value";
    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Chronicle.Compliance.GDPR;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.Reactors;
        using Library.Authors.Registration;
        using Xunit;

        namespace Library.Authors.Welcoming.when_an_author_is_registered;

        public record Ssn([property: PII] string Value);

        public interface INotifier
        {
            INotifier For(Ssn ssn);
            void Received(int count);
        }

        public static class Assertions
        {
            public static void ShouldEqual(this string actual, string expected) => Assert.Equal(expected, actual);
        }

        public class and_the_librarian_is_notified
        {
            readonly ReactorScenario<Welcomer> _scenario = new();
            readonly INotifier _notifier = null!;
            readonly string _sent = "sent";

            async Task Because() => await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new AuthorRegistered("Jane Austen", "UK"));

            [Fact] void should_welcome_the_author() => _scenario.ShouldHaveProduced<AuthorWelcomed>();

            [Fact] void should_notify_the_librarian() => ASSERTION;
        }
        """;

    [Fact]
    void should_not_state_an_unrecognized_marked_enum_value()
    {
        const string Value = "471123";
        var files = MarkedScenarioSources.Command("Code", "(Code)" + Value, MarkedScenarioSources.Pii, declarations: "public enum Code { Ordinary }");
        var result = new ScreenplayGenerator().Generate(Analyzed.Compile(files), new ScreenplayOptions());

        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("RegisterProject.Value", StringComparison.Ordinal));
        result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(Value, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("_notifier.For(new Ssn(\"" + MarkedValue + "\")).Received(1)", "Received")]
    [InlineData("new Ssn(\"" + MarkedValue + "\").Value.ShouldEqual(_sent)", "ShouldEqual")]
    public void should_report_the_reactor_assertion_without_its_marked_receiver(string assertion, string method)
    {
        var file = ("Library/Authors/Welcoming/when_an_author_is_registered/and_the_librarian_is_notified.cs", Scenario.Replace("ASSERTION", assertion, StringComparison.Ordinal));
        GenerateWith(Reactor, file);

        var report = ScenarioReports.Single();
        report.Code.ShouldEqual(ScreenplayDiagnosticCodes.ScenarioWithoutCounterpart);
        report.Message.ShouldContain(method);
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(MarkedValue, StringComparison.Ordinal));
    }
}
