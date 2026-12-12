// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_stage_event_publication : a_generated_document
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_the_publication_as_an_outbound_slice_that_binds_and_round_trips(bool authoring)
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = authoring }, stage_publication_source.Files());

        Result.Source.ShouldContain("slice Translate PublishOrderShipped");
        Result.Source.ShouldContain("direction outbound");
        Result.Source.ShouldContain("public event OrderShipped");
        Result.Source.ShouldContain("projection OrderShippedPublisher => OrderShipped");
        Result.Source.ShouldContain("from OrderPacked");
        Result.Source.ShouldContain("carrier = carrier");
        Result.Source.ShouldContain("status = \"packed\"");
        Result.Source.ShouldNotContain("reaction");
        Result.Source.ShouldNotContain("OrderShippedPublisher.cs");
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind).ShouldBeEmpty();
        AssertDocument();

        var slice = Bound.Value!.Model.Application.Modules.Single().Features.Single().Slices.Single(slice => slice.Name == "PublishOrderShipped");
        var @event = slice.Events.Single();
        slice.Projections.Single().Scope!.From.Single().Mappings
            .Select(mapping => @event.Properties.Single(property => property.Id == mapping.Target.Single()).Name)
            .ShouldEqual(["status", "carrier"]);
    }

    [Fact]
    public void should_keep_the_reactor_when_the_slice_has_other_behavior()
    {
        Generate(stage_publication_source.Files(local: true).Append((stage_publication_source.PublishPath + "Other.cs", Other)).ToArray());

        Result.Source.ShouldNotContain("direction outbound");
        Result.Source.ShouldContain("reaction");
        Result.Source.ShouldContain("OrderShippedPublisher.cs");
        AssertDocument();
    }

    const string Other = """
        namespace Library.Shipping.PublishOrderShipped;

        [global::Cratis.Chronicle.Reactors.ReactorAttribute]
        public class Notifier : global::Cratis.Chronicle.Reactors.IReactor
        {
            public void OnOrderShipped(OrderShipped @event, global::Cratis.Chronicle.Events.EventContext context) { }
        }
        """;
}
