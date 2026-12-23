// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

public class a_uuid_event_predicate : for_ScreenplayGenerator.given.a_generated_document
{
    protected const string Uuid = "f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e";
    protected const string Uppercase = "F5A0C7EF-2E5F-4C4D-8D25-62B477B75F4E";
    protected const string Parsed = $"Guid.Parse(\"{Uuid}\")";
    protected const string ParsedUppercase = $"Guid.Parse(\"{Uppercase}\")";
    protected const string Concept = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value);";
    protected const string Constructed = $"new ProjectId({Parsed})";
    protected const string Pii = "Cratis.Chronicle.Compliance.GDPR.PII";
    protected const string Encrypted = "Cratis.Chronicle.ProtectedValues.Encrypted";
    protected const string NotAudited = "Cratis.Arc.Chronicle.Commands.NotAudited";
    protected const string ScenarioName = "WhenRegisteringAndTheEventMatches";

    protected void GenerateExpectation(
        string predicate,
        string eventType = "Guid",
        string declarations = "",
        string? fixture = null,
        string eventMark = "",
        string extraEventProperty = "",
        string extraEventValue = "",
        string assertionAttribute = "[Fact]",
        string assertionParameter = "",
        string assertionSetup = "")
    {
        var commandProperty = fixture is null ? string.Empty : $", {eventType} Id";
        var commandValue = fixture is null ? string.Empty : $", {fixture}";
        var forwardedValue = fixture is null ? "default!" : "Id";
        var propertyMark = eventMark.Length == 0 ? string.Empty : $"[property: {eventMark}] ";
        var slice = $$"""
            using System;
            using System.Collections.Generic;
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Keys;
            using Cratis.Concepts;

            namespace Library.Projects.Registration;

            {{declarations}}

            [EventType]
            public record ProjectRegistered({{propertyMark}}{{eventType}} Id{{extraEventProperty}});

            [Command]
            public record RegisterProject([Key] string Key{{commandProperty}})
            {
                public ProjectRegistered Handle() => new({{forwardedValue}}{{extraEventValue}});
            }
            """;
        var scenario = $$"""
            using System;
            using System.Linq;
            using System.Threading.Tasks;
            using Cratis.Arc.Chronicle.Testing.Commands;
            using Cratis.Arc.Testing.Commands;
            using Cratis.Chronicle.Testing.EventSequences;
            using Xunit;

            namespace Library.Projects.Registration.when_registering;

            public class and_the_event_matches
            {
                const string IdText = "{{Uppercase}}";
                static readonly Guid Project = Guid.Parse(IdText);
                readonly CommandScenario<RegisterProject> _scenario = new();

                Task Because() => _scenario.Execute(new RegisterProject("project-1"{{commandValue}}));

                {{assertionAttribute}}
                Task should_append({{assertionParameter}})
                {
                    {{assertionSetup}}
                    return _scenario.EventSequence.ShouldHaveAppendedEvent<ProjectRegistered>("project-1", @event => {{predicate}});
                }
            }
            """;
        GenerateChecked(
            ("Library/Projects/Registration/Registration.cs", slice),
            ("Library/Projects/Registration/when_registering/and_the_event_matches.cs", scenario),
            (IntegrationTesting.Path, IntegrationTesting.Source));
    }

    protected void GenerateChecked(params (string Path, string Text)[] sources)
    {
        Analyzed.ErrorsIn(sources).ShouldBeEmpty();
        Generate(sources);
    }

    protected void AssertUuidStated(string uuid = Uuid)
    {
        Result.Source.Split('\n').Count(line => line.Trim() == $"id = \"{uuid}\"").ShouldEqual(2);
        AssertStated();
    }

    protected void AssertStated(string name = ScenarioName)
    {
        Result.Source.ShouldContain($"specification {name}");
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeEmpty();
        AssertDocument();
    }

    protected void AssertRefused()
    {
        Result.Source.ShouldNotContain($"specification {ScenarioName}");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("expected event predicate", StringComparison.Ordinal));
    }

    protected void AssertFixtureRefused()
    {
        Result.Source.ShouldNotContain($"specification {ScenarioName}");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("RegisterProject.Id", StringComparison.Ordinal));
    }

    protected void AssertProtected()
    {
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
            diagnostic.Message.Contains("marked as personal or secret data", StringComparison.Ordinal));
        AssertNoUuidDisclosed();
    }

    protected void AssertNoUuidDisclosed()
    {
        Result.Source.Contains(Uuid, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        Result.Diagnostics.ShouldEachConformTo(diagnostic => !diagnostic.Message.Contains(Uuid, StringComparison.OrdinalIgnoreCase));
    }
}
