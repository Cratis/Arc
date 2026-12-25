// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

public class from_a_reactor : a_uuid_event_predicate
{
    const string Slice = """
        using System;
        using Cratis.Arc.Chronicle.Reactors;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Reactors;

        namespace Library.Projects.Registration;

        [EventType] public record ProjectRegistered(Guid Id);
        [EventType] public record ProjectCatalogued(Guid Id);

        public class Cataloguer : IReactor
        {
            public ProjectCatalogued Catalogue(ProjectRegistered @event, EventContext context) => new(@event.Id);
        }
        """;

    const string Scenario = $$"""
        using System;
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Testing.Reactors;
        using Xunit;

        namespace Library.Projects.Registration.when_a_project_is_registered;

        public class and_the_project_is_catalogued
        {
            readonly ReactorScenario<Cataloguer> _scenario = new();

            async Task Because() =>
                await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ProjectRegistered({{Parsed}}));

            [Fact] void should_catalogue_the_project() =>
                _scenario.ShouldHaveProduced<ProjectCatalogued>(@event => @event.Id == {{ParsedUppercase}});
        }
        """;

    void Because() => GenerateChecked(
        ("Library/Projects/Registration/Registration.cs", Slice),
        ("Library/Projects/Registration/when_a_project_is_registered/and_the_project_is_catalogued.cs", Scenario),
        (IntegrationTesting.Path, IntegrationTesting.Source));

    [Fact]
    void should_state_the_uuid_in_the_produced_event()
    {
        AssertStated("WhenAProjectIsRegisteredAndTheProjectIsCatalogued");
        Result.Source.Split('\n').Count(line => line.Trim() == $"id = \"{Uuid}\"").ShouldEqual(2);
    }
}
