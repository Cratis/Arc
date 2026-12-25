// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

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

    /// <summary>The source declarations for the string-backed fixture concepts.</summary>
    public const string Concepts = """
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

            async Task Because() => await _scenario.Execute(new RegisterProject(COMMAND_ID, "Screenplay"));

            [Fact] async Task should_append() => await _scenario.ShouldHaveAppendedEvent<RegisterProject, ProjectRegistered>(
                SOURCE
                @event => PREDICATE);
        }
        """;

    const string ScenarioWithoutASource = """
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Cratis.Specifications;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.Specs;

        public class SCENARIO : Specification
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject(COMMAND_ID, "Screenplay"));

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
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
        }
        """;

    /// <summary>
    /// Analyzes the scenario projects alongside the project declaring the command and event.
    /// </summary>
    /// <param name="concepts">Whether both fixtures use source-declared concepts.</param>
    /// <param name="commandInputs">The command's inputs in the string fixture.</param>
    /// <param name="handler">The command's handler declaration.</param>
    /// <param name="statedSources">Whether each scenario asserts an event with a source distinct from the command's own, or a rejection, which states no source.</param>
    /// <returns>The neutral facts and diagnostics from Arc.</returns>
    public static AdapterContribution Analyze(bool concepts, string commandInputs, string handler, params bool[] statedSources) =>
        Analyze(
            concepts ? "[Key] ProjectId Id, ProjectLabel Label" : commandInputs,
            concepts ? "ProjectId Id, ProjectLabel Label" : "string Id, string Label",
            concepts ? Concepts : string.Empty,
            handler,
            statedSources);

    /// <summary>
    /// Analyzes the authored fixtures with explicit command, event and concept declarations.
    /// </summary>
    /// <param name="commandInputs">The command's positional properties.</param>
    /// <param name="eventInputs">The event's positional properties.</param>
    /// <param name="declarations">The extra declarations in the command's namespace.</param>
    /// <param name="handler">The command's handler declaration.</param>
    /// <param name="statedSources">Whether each scenario asserts an event with an explicit source, or a rejection, which states no source.</param>
    /// <param name="elsewhere">An unrelated source file and whether it belongs to another project.</param>
    /// <param name="identity">The command identifier and event source expressions, when the event carries only its label.</param>
    /// <param name="separateReferences">Whether each scenario project loads its own copies of the packages, as projects restored separately do.</param>
    /// <param name="predicate">The event predicate, or null to use the identity fixture's default.</param>
    /// <returns>The neutral facts and diagnostics from Arc.</returns>
    public static AdapterContribution Analyze(
        string commandInputs,
        string eventInputs,
        string declarations,
        string handler,
        IReadOnlyList<bool> statedSources,
        (string Text, bool SeparateProject)? elsewhere = null,
        (string CommandId, string EventSource)? identity = null,
        bool separateReferences = false,
        string? predicate = null)
    {
        var commandId = identity?.CommandId ?? "\"project\"";
        var eventSource = identity?.EventSource ?? "\"other-project\"";
        predicate ??= identity is null
            ? "@event.Id == \"project\" && @event.Label == \"Screenplay\""
            : "@event.Label == \"Screenplay\"";
        var slice = $$"""
            #nullable enable
            using Cratis.Arc.Chronicle.Commands;
            using Cratis.Arc.Commands.ModelBound;
            using Cratis.Chronicle.Compliance.GDPR;
            using Cratis.Chronicle.Events;
            using Cratis.Chronicle.Keys;
            using Cratis.Chronicle.ProtectedValues;
            using Cratis.Concepts;

            namespace Projects.Projects.Registration.RegisterProject;

            {{declarations}}

            [EventType]
            public record ProjectRegistered({{eventInputs}});

            [Command]
            public record RegisterProject({{commandInputs}})
            {
                public {{handler}}
            }
            """;
        const string unrelatedPath = "Projects/Archives/StoredProjects.cs";
        (string Path, string Text) sliceSource = ("Projects/Registration/RegisterProject/RegisterProject.cs", slice);
        var application = elsewhere is { SeparateProject: false } local
            ? Analyzed.Project("Projects", [], sliceSource, (unrelatedPath, local.Text))
            : Analyzed.Project("Projects", [], sliceSource);
        var applicationProject = SourceProjects.Create("Projects", DotNetProjectRole.Application, application);
        var reference = application.ToMetadataReference();
        var projects = statedSources.Select(statedSource =>
        {
            var name = statedSource ? "when_registering" : "when_registering_without_a_source";
            var project = $"Projects.{name}";
            var source = (statedSource ? Scenario : ScenarioWithoutASource).Replace("SCENARIO", name, StringComparison.Ordinal)
                .Replace("SOURCE", $"{eventSource},", StringComparison.Ordinal)
                .Replace("COMMAND_ID", commandId, StringComparison.Ordinal)
                .Replace("PREDICATE", predicate, StringComparison.Ordinal);
            var compilation = Analyzed.Project(
                project,
                [reference],
                ($"Projects/Registration/RegisterProject/{name}.cs", source),
                ("Integration/Assertions.cs", Assertions),
                (IntegrationTesting.Path, IntegrationTesting.Source));
            return SourceProjects.Create(project, DotNetProjectRole.Specifications, separateReferences ? WithSeparateReferences(compilation) : compilation);
        }).Prepend(applicationProject);
        if (elsewhere is { SeparateProject: true } external)
        {
            const string archiveName = "Projects.zzArchive";
            var archive = Analyzed.Project(archiveName, [reference], (unrelatedPath, external.Text));
            projects = projects.Append(SourceProjects.Create(archiveName, DotNetProjectRole.Application, archive));
        }

        return new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext(projects),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
    }

    /// <summary>
    /// Loads every package again, so the application's symbols are retargeted when the scenario project reads them.
    /// </summary>
    /// <param name="compilation">The scenario project.</param>
    /// <returns>The same project over its own copies of the packages.</returns>
    public static Compilation WithSeparateReferences(Compilation compilation) => compilation.WithReferences(
        compilation.References.Select(reference => reference is PortableExecutableReference { FilePath: { } path }
            ? MetadataReference.CreateFromFile(path)
            : reference));

    /// <summary>
    /// Determines whether the fact establishes new identity evidence for a sourced step.
    /// </summary>
    /// <param name="fact">The contributed fact.</param>
    /// <returns>Whether the fact can establish identity or one of its types.</returns>
    public static bool IsIdentityFact(GenerationFact fact) => fact is ArtifactMemberRoleFact or ConceptRepresentationFact or
        ArtifactFact { Definition.Key.Kind: ArtifactKind.Concept } or RelationshipFact { Definition.Key.Kind: RelationshipKind.Produces };
}
