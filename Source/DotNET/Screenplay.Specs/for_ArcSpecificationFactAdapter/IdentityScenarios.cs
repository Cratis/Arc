// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

/// <summary>
/// Provides authored command scenarios for testing literal event source binding.
/// </summary>
internal static class IdentityScenarios
{
    /// <summary>The plain string command's inputs.</summary>
    public const string StringInputs = "[Key] string Id, string Label";

    /// <summary>The handler that returns the stated event.</summary>
    public const string ReturnsEvent = "ProjectRegistered Handle() => new(Id, Label);";

    const string Concepts = """
        public record ProjectId(string Value) : ConceptAs<string>(Value)
        {
            public static implicit operator ProjectId(string value) => new(value);
        }

        public record ProjectLabel(string Value) : ConceptAs<string>(Value)
        {
            public static implicit operator ProjectLabel(string value) => new(value);
        }
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.Specs;

        public class SCENARIO : Specification
        {
            readonly CommandScenario<RegisterProject> _scenario = new();

            async Task Because() => await _scenario.Execute(new RegisterProject("project", "Screenplay"));

            [Fact] async Task should_append() => await _scenario.ShouldHaveAppendedEvent<RegisterProject, ProjectRegistered>(
                SOURCE
                @event => @event.Id == "project" && @event.Label == "Screenplay");
        }
        """;

    const string Assertions = """
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Events;

        namespace Cratis.Arc.Chronicle.Testing.Commands;

        public static class CommandScenarioChronicleAssertionExtensions
        {
            public static Task ShouldHaveAppendedEvent<TCommand, TEvent>(
                this CommandScenario<TCommand> scenario, EventSourceId eventSourceId, Func<TEvent, bool> predicate) => Task.CompletedTask;

            public static Task ShouldHaveAppendedEvent<TCommand, TEvent>(
                this CommandScenario<TCommand> scenario, Func<TEvent, bool> predicate) => Task.CompletedTask;
        }
        """;

    /// <summary>
    /// Analyzes the scenario projects alongside the project declaring the command and event.
    /// </summary>
    /// <param name="concepts">Whether both fixtures use source-declared concepts.</param>
    /// <param name="commandInputs">The command's inputs in the string fixture.</param>
    /// <param name="handler">The command's handler declaration.</param>
    /// <param name="statedSources">Whether each scenario states an event source distinct from the command's own source.</param>
    /// <returns>The neutral facts and diagnostics from Arc.</returns>
    public static AdapterContribution Analyze(bool concepts, string commandInputs, string handler, params bool[] statedSources)
    {
        var (id, label) = concepts ? ("ProjectId", "ProjectLabel") : ("string", "string");
        var inputs = concepts ? "[Key] ProjectId Id, ProjectLabel Label" : commandInputs;
        var slice = $$"""
            #nullable enable
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Keys;
            using Cratis.Concepts;

            namespace Projects.Projects.Registration.RegisterProject;

            {{(concepts ? Concepts : string.Empty)}}

            [EventType]
            public record ProjectRegistered({{id}} Id, {{label}} Label);

            [Command]
            public record RegisterProject({{inputs}})
            {
                public {{handler}}
            }
            """;
        var application = Analyzed.Project("Projects", [], ("Projects/Registration/RegisterProject/RegisterProject.cs", slice));
        var applicationProject = SourceProjects.Create("Projects", DotNetProjectRole.Application, application);
        var reference = application.ToMetadataReference();
        var projects = statedSources.Select(statedSource =>
        {
            var name = statedSource ? "when_registering" : "when_registering_without_a_source";
            var project = $"Projects.{name}";
            var source = Scenario.Replace("SCENARIO", name, StringComparison.Ordinal)
                .Replace("SOURCE", statedSource ? "\"other-project\"," : string.Empty, StringComparison.Ordinal);
            var compilation = Analyzed.Project(
                project,
                [reference],
                ($"Projects/Registration/RegisterProject/{name}.cs", source),
                ("Integration/Assertions.cs", Assertions),
                (IntegrationTesting.Path, IntegrationTesting.Source));
            return SourceProjects.Create(project, DotNetProjectRole.Specifications, compilation);
        }).Prepend(applicationProject);
        return new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext(projects),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }

    /// <summary>
    /// Determines whether the fact establishes new identity evidence for a sourced step.
    /// </summary>
    /// <param name="fact">The contributed fact.</param>
    /// <returns>Whether the fact can establish identity or one of its types.</returns>
    public static bool IsIdentityFact(GenerationFact fact) => fact is ArtifactMemberRoleFact or ConceptRepresentationFact or
        ArtifactFact { Definition.Key.Kind: ArtifactKind.Concept } or RelationshipFact { Definition.Key.Kind: RelationshipKind.Produces };
}
