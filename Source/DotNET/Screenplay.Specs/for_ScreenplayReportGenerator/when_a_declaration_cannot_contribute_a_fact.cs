// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;
using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions.given;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_a_declaration_cannot_contribute_a_fact : a_reacting_application
{
    const string Reactor = """
        public class Welcomer : IReactor
        {
            public AuthorWelcomed Welcome(AuthorRegistered @event, EventContext context) => new(@event.Name, "Welcome");
        }
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.Reactors;
        using Library.Authors.Registration;
        using Xunit;

        namespace Library.Authors.Welcoming.when_an_author_is_registered;

        public class and_the_author_is_welcomed
        {
            readonly ReactorScenario<Welcomer> _scenario = new();

            async Task Because() =>
                await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new AuthorRegistered("Jane Austen", "UK"));

            [Fact] void should_welcome_the_author() =>
                _scenario.ShouldHaveProduced<AuthorWelcomed>(e => e.Name == "Jane Austen" && e.Greeting == "Welcome");
        }
        """;

    [Theory]
    [InlineData("specification", "when_an_author_is_registered_and_the_author_is_welcomed", ScreenplayReportOmissionReason.NoCertainTarget)]
    [InlineData("command", "RegisterAuthor", ScreenplayReportOmissionReason.UnresolvedSubject)]
    public void should_explain_why_the_declaration_has_no_fact(string kind, string name, ScreenplayReportOmissionReason reason)
    {
        var projects = reason == ScreenplayReportOmissionReason.NoCertainTarget
            ? [ReportProjects.For(ReactorScenario())]
            : ProjectsSharingASourceTree();
        var result = new ScreenplayReportGenerator().Generate(projects, new());
        result.OmittedDeclarations.ShouldContain(new ScreenplayReportOmission(kind, name, reason));
    }

    static Microsoft.CodeAnalysis.Compilation ReactorScenario() => Analyzed.Compile(
        ("Library/Authors/Registration/Registration.cs", Registration),
        ("Library/Authors/Welcoming/Welcoming.cs", Welcoming + Reactor),
        (IntegrationTesting.Path, IntegrationTesting.Source),
        ("Library/Authors/Welcoming/when_an_author_is_registered/and_the_author_is_welcomed.cs", Scenario));

    static DotNetProjectCompilation[] ProjectsSharingASourceTree()
    {
        var compilation = Analyzed.Compile((Analyzed.SlicePath, LibrarySource.AuthorRegistration));
        return [ReportProjects.For(compilation), ReportProjects.For(compilation.WithAssemblyName("Library.Linked"))];
    }
}
