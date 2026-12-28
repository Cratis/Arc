// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_running;

public class the_same_declaration_in_two_projects : Specification
{
    const string Declarations = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;

        namespace Library.Ordering.Placing;

        [EventType]
        public record OrderPlaced(string Reference);

        [Command]
        public record PlaceOrder(string Reference)
        {
            public OrderPlaced Handle() => new(Reference);
        }
        """;

    Compilation _adapter;
    Compilation _application;
    ScreenplayGenerationRun _run;
    ScreenplayGenerationRun _reversed;

    void Establish()
    {
        _adapter = Analyzed.Project("Library.Adapter", [], ("Source/Library.Adapter/Ordering/Placing/Placing.cs", Declarations));
        _application = Analyzed.Project("Library", [], ("Source/Library/Ordering/Placing/Placing.cs", Declarations));
    }

    void Because()
    {
        var generator = new ScreenplayGenerator();
        _run = generator.Run([_adapter, _application], new());
        _reversed = generator.Run([_application, _adapter], new());
    }

    [Fact] void should_give_the_same_document() => _reversed.Source.ShouldEqual(_run.Source);
    [Fact] void should_declare_the_command_once() => _run.EmittedModel.Slices.Single().Commands.Count().ShouldEqual(1);
    [Fact] void should_report_the_repeated_declarations() => _run.Diagnostics.Count(_ => _.Code == ScreenplayDiagnosticCodes.RepeatedDeclarationAcrossProjects).ShouldEqual(2);
}
