// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class in_a_reactor_scenario : a_reacting_application
{
    const string Reactor = """
        public class Welcomer : IReactor
        {
            public AuthorWelcomed Welcome(AuthorRegistered @event, EventContext context) => new(@event.Name, "Welcome");
        }
        """;

    [Theory]
    [InlineData("_scenario.Given.ForEventSource(_id).History(new AuthorFiled(FixtureValue));", "History")]
    [InlineData("_scenario.Given.ForEventSource(_id).History(new AuthorFiled(FixtureValue), new AuthorFiled(\"UK\"));", "History")]
    [InlineData("_scenario.Given.ForEventSource(_id).NoReadModel<AuthorFiled>();", "NoReadModel")]
    [InlineData("await _scenario.Given.Page(new EventForEventSourceId(_id, new AuthorFiled(FixtureValue)));", "Page")]
    [InlineData("await _scenario.Redeliver(new RecordedOccurrence(new AuthorRegistered(FixtureValue, \"UK\"), default!));", "Redeliver")]
    public void should_leave_out_the_scenario_and_name_the_call(string addition, string call)
    {
        var scenario = $$"""
            using System.Threading.Tasks;
            using Cratis.Chronicle.EventSequences;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Testing.Reactors;
            using Library.Authors.Registration;
            using Xunit;

            namespace Library.Authors.Welcoming.when_an_author_is_registered;

            public class and_the_author_is_welcomed
            {
                const string FixtureValue = "{{StartingStateScenarios.FixtureValue}}";
                readonly ReactorScenario<Welcomer> _scenario = new();
                readonly EventSourceId _id = EventSourceId.New();

                async Task Establish()
                {
                    await _scenario.Given.ForEventSource(_id).Events(new AuthorFiled("UK"));
                    {{addition}}
                }

                async Task Because() =>
                    await _scenario.Given.ForEventSource(_id).Events(new AuthorRegistered("Jane Austen", "UK"));

                [Fact] void should_welcome_the_author() =>
                    _scenario.ShouldHaveProduced<AuthorWelcomed>(e => e.Name == "Jane Austen" && e.Greeting == "Welcome");
            }
            """;
        LeftOutScenario.Assert(
            [
                ("Library/Authors/Registration/Registration.cs", Registration),
                ("Library/Authors/Welcoming/Welcoming.cs", Welcoming + Reactor),
                ("Library/Authors/Welcoming/when_an_author_is_registered/and_the_author_is_welcomed.cs", scenario),
                (IntegrationTesting.Path, IntegrationTesting.Source)
            ],
            call);
    }
}
