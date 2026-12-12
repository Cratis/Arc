// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_stage_publication_specification : a_generated_document
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void should_recover_the_appended_event_and_the_expected_publication(bool qualified, bool multiword)
    {
        Generate(stage_publication_specification_source.Files(qualified, multiword));

        AssertDocument();
        Result.Diagnostics.Where(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Warning).ShouldBeEmpty();
        var specification = Result.Model.Slices.Single(slice => slice.Name == "PublishOrderShipped").Specifications.Single();
        specification.Name.ShouldEqual("PublishingAPackedOrder");
        specification.Publication.ShouldEqual("OrderShippedPublisher");
        var carrier = multiword ? "ShippingCarrier" : "Carrier";
        specification.When!.Name.ShouldEqual("OrderPacked");
        specification.When.For.ShouldEqual(new LiteralSource("3fa85f64-5717-4562-b3fc-2c963f66afa6"));
        specification.When.Values.ShouldEqual([new PropertyMappingModel(carrier, new LiteralSource("DHL"))]);
        var expected = specification.Then.Single();
        expected.Name.ShouldEqual("OrderShipped");
        expected.Values.ShouldEqual([new PropertyMappingModel(carrier, new LiteralSource("DHL")), new PropertyMappingModel("Status", new LiteralSource("packed"))]);

        var boundSlice = Bound.Value!.Model.Application.Modules.Single().Features.Single().Slices.Single(slice => slice.Name == "PublishOrderShipped");
        boundSlice.Direction.ShouldEqual(SemanticTranslationDirection.Outbound);
        var bound = boundSlice.Specifications.Single();
        bound.Name.ShouldEqual(specification.Name);
        bound.WhenAppended.ShouldNotBeNull();
        bound.WhenAppended!.EventSource!.Value.ShouldEqual<SemanticValue>(new SemanticTextValue("3fa85f64-5717-4562-b3fc-2c963f66afa6"));
        bound.ThenEvents.Single().EventContract.ShouldEqual(boundSlice.Events.Single().Id);
    }
}
