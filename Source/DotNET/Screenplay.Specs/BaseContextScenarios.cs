// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay;

/// <summary>Provides scenarios inheriting from base contexts that live outside the application's own source.</summary>
internal static class BaseContextScenarios
{
    /// <summary>The generic base context that seeds an event.</summary>
    public const string SeededContext = "Shared.Testing.given.a_seeded_scenario<TCommand>";

    /// <summary>The base context without a visible setup step.</summary>
    public const string PlainContext = "Shared.Testing.given.a_plain_context";

    const string SharedContexts = """

        namespace Shared.Testing.given
        {
            using Cratis.Arc.Chronicle.Testing.Commands;
            using Cratis.Arc.Testing.Commands;

            [EventType] public record SomethingPrior(string Name);

            public abstract class a_seeded_scenario<TCommand> : Cratis.Specifications.Specification
            {
                protected readonly CommandScenario<TCommand> _scenario = new();

                async Task Establish() => await _scenario.EventScenario.Given.ForEventSource("prior").Events(new SomethingPrior("fixture-value-not-for-diagnostics"));
            }

            public abstract class a_plain_context : Cratis.Specifications.Specification;
        }

        namespace Cratis.Chronicle.XUnit.Integration
        {
            public abstract class ChronicleOrleansFixture<TFixture>;

            public abstract class Specification<TFixture> : ChronicleOrleansFixture<TFixture>;
        }
        """;

    const string OwnScenario = "readonly CommandScenario<RegisterProject> _scenario = new();";

    /// <summary>Gets the scenarios inheriting from a base without analyzed source, and the base each warning must name.</summary>
    public static (string Name, string Base, Compilation Compilation)[] Unread =>
    [
        ("compiled seeding base", SeededContext, Command("Shared.Testing.given.a_seeded_scenario<RegisterProject>", ownScenario: false)),
        ("compiled base without visible setup", PlainContext, Command(PlainContext)),
        ("compiled base behind a source base", PlainContext, Command("an_intermediate_context", $"public abstract class an_intermediate_context : {PlainContext};")),
        ("compiled base of a held slice", PlainContext, Slice()),
        ("project left out of the analysis", PlainContext, Command(PlainContext, shared: SharedProject.ToMetadataReference()))
    ];

    /// <summary>Gets the scenarios whose bases are all in source or known framework bases.</summary>
    public static (string Name, Compilation Compilation)[] Read =>
    [
        ("specification framework base", Command("Specification")),
        ("integration framework base", Command("Cratis.Chronicle.XUnit.Integration.Specification<object>")),
        ("source base", Command("an_intermediate_context", "public abstract class an_intermediate_context : Specification;"))
    ];

    /// <summary>Gets a scenario inheriting from a project that is analyzed together with the application.</summary>
    public static Compilation[] AnalyzedTogether => [Command(PlainContext), SharedProject];

    static Compilation SharedProject => Analyzed.Project("Shared.Testing", [], ("Shared.Testing/Contexts.cs", IntegrationTesting.Source + SharedContexts));

    static MetadataReference SharedPackage => Analyzed.Package("Shared.Testing", IntegrationTesting.Source + SharedContexts);

    static Compilation Command(string baseType, string context = "", bool ownScenario = true, MetadataReference? shared = null) => Analyzed.Project(
        "Projects",
        [shared ?? SharedPackage],
        StartingStateScenarios.With("command")
            .Where(_ => _.Path != IntegrationTesting.Path)
            .Select(_ => (_.Path, _.Text
                .Replace("public class and_issuing_a_command : Specification", $"{context}\npublic class and_issuing_a_command : {baseType}", StringComparison.Ordinal)
                .Replace(OwnScenario, ownScenario ? OwnScenario : string.Empty, StringComparison.Ordinal)))
            .ToArray());

    static Compilation Slice() => Analyzed.Compile(
        [Analyzed.Package("Shared.Contexts", "namespace Shared.Testing.given; public abstract class a_plain_context;")],
        SliceRejectionSources.With()
            .Select(_ => (_.Path, _.Text.Replace("public class with_an_empty_name", $"public class with_an_empty_name : {PlainContext}", StringComparison.Ordinal)))
            .ToArray());
}
