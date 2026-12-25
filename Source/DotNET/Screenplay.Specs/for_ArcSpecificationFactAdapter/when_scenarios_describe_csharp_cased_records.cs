// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Verification;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Cratis.Screenplay.Printing;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_scenarios_describe_csharp_cased_records
{
    const string Handler = "ProjectRegistered Handle() => new(Id, Label);";

    [Fact]
    public void should_recover_a_command_scenario_in_a_document_that_binds()
    {
        var contribution = IdentityScenarios.Analyze(false, IdentityScenarios.StringInputs, Handler, true);
        var lowering = new ScreenplayLowerer().Lower(new GenerationResolver().Resolve([contribution]), "Projects");
        var source = new ScreenplayPrinter().Print(lowering.Application);

        var verification = new ScreenplayVerifier().Verify(source);

        lowering.Diagnostics.ShouldBeEmpty();
        source.ShouldContain("when RegisterProject");
        source.ShouldContain("then ProjectRegistered");
        verification.Errors.ShouldBeEmpty();
        verification.BindingDiagnostics.Where(_ => _.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("[Key] string Id, string id", "string Id, string Label", "RegisterProject")]
    [InlineData("[Key] string Id, string Label", "string Id, string id", "ProjectRegistered")]
    public void should_refuse_a_scenario_whose_property_names_collide(string commandInputs, string eventInputs, string artifact)
    {
        var contribution = IdentityScenarios.Analyze(
            commandInputs,
            eventInputs,
            string.Empty,
            "ProjectRegistered Handle() => new(Id, Id);",
            [true],
            predicate: "@event.Id == \"project\"");

        var diagnostic = contribution.Diagnostics.Single();
        diagnostic.Code.ShouldEqual("ARCSP0001");
        diagnostic.Message.ShouldContain(artifact);
        contribution.Facts.ShouldBeEmpty();
    }
}
