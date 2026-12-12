// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_near_miss_publication_specification : a_generated_document
{
    [Theory]
    [InlineData("async Task Because()", "[Fact] void should_have_another_assertion() => true.ShouldBeTrue(); async Task Because()")]
    [InlineData("_published.Count.ShouldEqual(1)", "_published.Count.ShouldEqual(2)")]
    [InlineData("@event.Carrier == _carrier", "@event.Carrier != _carrier")]
    [InlineData("_reactor = new OrderShippedPublisher(_store);", "_history.Add(default!); _reactor = new OrderShippedPublisher(_store);")]
    [InlineData("_outbox.Append(Arg.Any<EventSourceId>(), Arg.Any<object>())", "_outbox.Append(Arg.Any<EventSourceId>(), Arg.Any<object>(), tags: [\"shipping\"])")]
    [InlineData("new OrderPacked(_carrier)", "new OrderPacked(\"DHL\")")]
    [InlineData("Guid.Parse(\"3fa85f64-5717-4562-b3fc-2c963f66afa6\")", "Guid.NewGuid()")]
    [InlineData("[Fact] void should_produce_event_1_with_status", "[Fact] void should_preserve_destination_1() => _published[0].EventSourceId.ShouldEqual((EventSourceId)_orderId); [Fact] void should_produce_event_1_with_status")]
    [InlineData("OnOrderPacked(new OrderPacked(_carrier)", "OnOrderPacked(new DerivedOrderPacked(_carrier)")]
    [InlineData("public class when_publishing_a_packed_order", "static class ExtraAssertions { internal static void ShouldEqual(this int _, int expected) { } } public class when_publishing_a_packed_order")]
    public void should_report_the_claimed_scenario_without_recovering_it(string before, string after)
    {
        Generate(stage_publication_specification_source.Files(mutate: source => source.Replace(before, after, StringComparison.Ordinal) +
            "\npublic record DerivedOrderPacked(string Carrier) : OrderPacked(Carrier);"));

        AssertRefused();
    }

    [Fact]
    public void should_refuse_a_scenario_with_a_lookalike_test_attribute()
    {
        Generate(stage_publication_specification_source.Files(mutate: source => source.Replace("using Xunit;", string.Empty, StringComparison.Ordinal) +
            "\ninternal sealed class Fact : Attribute { }"));

        AssertRefused();
    }

    [Fact]
    public void should_refuse_a_tagged_publication_target()
    {
        Generate(stage_publication_specification_source.Files(tagged: true));

        AssertRefused();
    }

    [Fact]
    public void should_not_recover_a_scenario_whose_reactor_is_not_a_publication()
    {
        Generate(stage_publication_specification_source.Files(mutatePublisher: source => source.Replace("throw new PublicationAppendFailed();", "return;", StringComparison.Ordinal)));

        AssertNotRecovered();
        Result.Model.Slices.SelectMany(slice => slice.Publications).ShouldBeEmpty();
    }

    void AssertRefused()
    {
        AssertDocument();
        AssertNotRecovered();
        Result.Model.Slices.Single(slice => slice.Name == "PublishOrderShipped").Publications.Single().Identifier.ShouldEqual("OrderShippedPublisher");
        PublicationScenarioWarnings().Count().ShouldEqual(1);
    }

    void AssertNotRecovered() => Result.Model.Slices.SelectMany(slice => slice.Specifications)
        .Where(specification => specification.Name == "PublishingAPackedOrder").ShouldBeEmpty();

    IEnumerable<ScreenplayDiagnostic> PublicationScenarioWarnings() => Result.Diagnostics.Where(diagnostic =>
        diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Location is { } identifier &&
        identifier.EndsWith(".when_publishing_a_packed_order", StringComparison.Ordinal));
}
