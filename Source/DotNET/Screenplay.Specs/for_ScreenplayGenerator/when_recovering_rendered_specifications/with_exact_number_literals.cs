// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_exact_number_literals : for_ScreenplayGenerator.given.a_generated_document
{
    void Because() => Generate(
        new ScreenplayOptions { Domain = "Numbers", Module = "Numbers", SegmentsToSkip = 1, AuthoringOnlyConstructs = true },
        RenderedNumberLiteralSources.Sources());

    [Fact]
    void should_bind_the_recovered_document_as_v11()
    {
        AssertDocument();
        Bound.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V11);
    }

    [Fact]
    void should_recover_both_rendered_specifications_without_refusal() =>
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == "SP0039").ShouldBeEmpty();

    [Fact]
    void should_round_trip_the_authored_model()
    {
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Library"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument("application"), "application", "application.play", RenderedNumberLiteralSources.Document);
        var expected = new SemanticModelCompiler().Compile("Library", SemanticDocumentSet.Create([document], catalog));
        Assert.True(expected.Success, string.Join(Environment.NewLine, expected.Diagnostics));
        Assert.True(SemanticModelSerializer.Serialize(Bound.Value!.Model).SequenceEqual(SemanticModelSerializer.Serialize(expected.Value!.Model)), Result.Source);
    }
}
