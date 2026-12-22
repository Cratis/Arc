// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_configures_generated_values : Specification
{
    const string Slice = """
        using System;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Concepts;

        namespace Projects.Projects.Registration.RegisterProject;

        public record ReceiptId(Guid Value) : ConceptAs<Guid>(Value), IGeneratable<ReceiptId>
        {
            public ReceiptId(string value) : this(Guid.Parse(value)) { }
            public static ReceiptId New() => new(GenerateValue.Uuid());
        }

        [Command]
        public record AllocateReceipt(string Title)
        {
            public ReceiptId Handle([GeneratedValue] ReceiptId receipt) => receipt;
        }

        [Command]
        public record ReleaseReceipt
        {
            public void Handle() { }
        }
        """;

    const string Scenario = """
        using System.Threading.Tasks;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Projects.Projects.Registration.RegisterProject;
        using Xunit;

        namespace Projects.Projects.Registration.RegisterProject.when_rejecting_a_duplicate;

        public class when_rejecting_a_duplicate
        {
            SCENARIO
            Result _result = null!;

            void Establish() => ESTABLISH;

            async Task Because() => _result = await _scenario.Execute(new AllocateReceipt("Receipt"));

            [Fact] void should_not_succeed() => _result.ShouldHaveValidationErrors();
        }
        """;

    /// <summary>One extension block: two equal blocks share a synthesized type, which source structures report as a duplicate.</summary>
    const string Pins = """
        namespace Cratis.Arc.Testing.Commands;
        public static class CommandScenarioGeneratedValueExtensions
        {
            extension<TCommand>(CommandScenario<TCommand> scenario)
            {
                public CommandScenario<TCommand> PinGeneratedValue(string name, object value) => scenario;
                public CommandScenario<TCommand> AllowGeneration() => scenario;
            }
        }
        """;

    const string Plain = "readonly CommandScenario<AllocateReceipt> _scenario = new();";

    [Theory]
    [InlineData("""PinGeneratedValue("receipt", "pinned")""")]
    [InlineData("AllowGeneration()")]
    public void should_block_at_a_configuration_where_the_scenario_is_created(string configuration)
    {
        var declaration = $"readonly CommandScenario<AllocateReceipt> _scenario = new CommandScenario<AllocateReceipt>().{configuration};";

        var contribution = Analyze(declaration, "_ = 0");

        contribution.Facts.ShouldBeEmpty();
        var diagnostic = contribution.Diagnostics.Single(_ => _.Code == "ARCSP0001");
        diagnostic.Source!.StartLine.ShouldEqual(Array.FindIndex(Scenario.Split('\n'), line => line.Contains("SCENARIO", StringComparison.Ordinal)) + 1);
    }

    [Fact]
    public void should_not_block_on_a_pin_for_the_scenario_of_another_command()
    {
        const string declarations = $"""
            {Plain}
            readonly CommandScenario<ReleaseReceipt> _other = new CommandScenario<ReleaseReceipt>().PinGeneratedValue("receipt", "pinned");
            """;

        var contribution = Analyze(declarations, "_ = 0");

        contribution.Diagnostics.ShouldBeEmpty();
        contribution.Facts.OfType<SpecificationScenarioFact>().Count().ShouldEqual(1);
    }

    [Fact]
    public void should_block_a_literal_pin_of_the_issued_command()
    {
        const string establish = """_scenario.PinGeneratedValue("receipt", new ReceiptId("11111111-1111-4111-8111-111111111111"))""";
        var compilation = Compile(Plain, establish);
        var type = compilation.GetTypeByMetadataName("Projects.Projects.Registration.RegisterProject.when_rejecting_a_duplicate.when_rejecting_a_duplicate")!;
        var specification = new SpecificationReader(new SemanticModels([compilation]), new ScreenplayDiagnostics()).Read(type, "when rejecting a duplicate");

        var contribution = Analyze(Plain, establish);

        specification!.GeneratedValues.Count.ShouldEqual(1);
        contribution.Facts.ShouldBeEmpty();
        contribution.Diagnostics.Count(_ => _.Code == "ARCSP0001").ShouldEqual(1);
    }

    static Compilation Compile(string declarations, string establish) => Analyzed.Compile(
    [
        ("Projects/Registration/RegisterProject/RegisterProject.cs", Slice),
        ("Projects/Registration/RegisterProject/when_rejecting_a_duplicate.cs", Scenario
            .Replace("SCENARIO", declarations.ReplaceLineEndings(" "), StringComparison.Ordinal)
            .Replace("ESTABLISH", establish, StringComparison.Ordinal)),
        ("Testing/Pins.cs", Pins),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ]);

    static AdapterContribution Analyze(string declarations, string establish) =>
        new ArcSpecificationFactAdapter().Analyze(
            new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, Compile(declarations, establish))]),
            new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
}
