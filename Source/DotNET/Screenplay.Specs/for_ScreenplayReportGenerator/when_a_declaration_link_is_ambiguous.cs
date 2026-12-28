// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Arc.Screenplay.Reporting;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_a_declaration_link_is_ambiguous : Specification
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void should_not_link_either_claim_when_the_address_is_ambiguous(bool twoPrintedDeclarations, bool claimWithoutSource)
    {
        var project = ReportProjects.For(Analyzed.Compile(RenderedEnumCommandSources.Sources()));
        var run = new ScreenplayGenerator().Run([project], new());
        var slice = run.EmittedModel.Slices.Single(slice => slice.Commands.Any(command => command.Name == "RecordStatus"));
        var facts = new ScreenplayFacts(new SourceDeclarations([project]));
        var ids = slice.Commands.Select(command => facts.ArtifactId(ArtifactKind.Command, command.DeclaredAt)!).ToArray();
        var links = new PrintedDeclarationLinks(facts);
        links.From(run, ids).Count().ShouldEqual(2);

        var ambiguous = twoPrintedDeclarations ? WithDuplicateDeclarations(run) : run with
        {
            EmittedModel = run.EmittedModel with
            {
                Slices = run.EmittedModel.Slices.Select(item => item != slice ? item : item with
                {
                    Commands = item.Commands.Select(command => command.Name == "RecordStatus" ? command : command with
                    {
                        Name = "RecordStatus",
                        DeclaredAt = claimWithoutSource ? default : command.DeclaredAt
                    })
                })
            }
        };

        links.From(ambiguous, ids).ShouldBeEmpty();
    }

    static ScreenplayGenerationRun WithDuplicateDeclarations(ScreenplayGenerationRun run)
    {
        var application = run.Emission.Application;
        application = application with
        {
            Modules = application.Modules.Select(module => module with { Features = module.Features.Select(DuplicateCommands) })
        };
        return run with { Emission = run.Emission with { Application = application, Source = new ScreenplayPrinter().Print(application) } };
    }

    static FeatureSyntax DuplicateCommands(FeatureSyntax feature) => feature with
    {
        Features = feature.Features.Select(DuplicateCommands),
        Slices = feature.Slices.Select(slice => slice with { Commands = [.. slice.Commands, .. slice.Commands] })
    };
}
