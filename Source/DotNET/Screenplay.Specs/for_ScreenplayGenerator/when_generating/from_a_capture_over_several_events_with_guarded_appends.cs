// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_capture_over_several_events_with_guarded_appends : a_generated_document
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_one_capture_with_every_source_and_guarded_append(bool shortened)
    {
        Generate(shortened ? rich_capture_source.ShortenedFiles() : rich_capture_source.Files());

        Result.Source.ShouldContain("slice Translate ReceiveOrders");
        Result.Source.ShouldContain("direction inbound");
        Result.Source.ShouldContain("capture Feed");
        Result.Source.ShouldContain("from Arrived");
        Result.Source.ShouldContain("from Labelled");
        Result.Source.ShouldContain("key id");
        Result.Source.ShouldContain("append Added");
        Result.Source.ShouldContain("when added");
        Result.Source.ShouldContain("when status from \"sent\" to \"delivered\"");
        Result.Source.ShouldContain("when label");
        Result.Source.ShouldContain("public event Arrived from \"carrier\"");
        Result.Source.ShouldContain("public event Labelled from \"carrier\"");
        Result.Source.ShouldNotContain("reaction");
        Result.Source.ShouldNotContain("file Sales/Orders/ReceiveOrders/Feed.cs");
        AssertDocument();

        var capture = Bound.Value!.Model.Application.Modules.Single().Features.SelectMany(Flatten).Single(slice => slice.Name == "ReceiveOrders").Captures.Single();
        capture.EventsSource!.Events.Length.ShouldEqual(2);
        capture.Appends.Length.ShouldEqual(3);
    }

    [Fact]
    public void should_recover_the_shortened_form_as_the_qualified_form_is()
    {
        Generate(rich_capture_source.Files());
        var expected = Result.Source;

        Generate(rich_capture_source.ShortenedFiles());

        Result.Source.ShouldEqual(expected);
    }

    [Theory]
    [InlineData("== \"delivered\"", "== \"shipped\"")]
    [InlineData("(Changed(previous, current, \"label\"))", "(Changed(previous, current, \"status\"))")]
    [InlineData("if (previous is null)", "if (previous is not null)")]
    [InlineData("/2\") });", "/3\") });")]
    [InlineData("&& Text(current.GetValueOrDefault(\"status\")) == \"delivered\"", "&& Text(current.GetValueOrDefault(\"status\")) == \"delivered\" && @event is not null")]
    public void should_keep_a_reactor_whose_second_handler_differs_from_the_template(string before, string after)
    {
        Generate(rich_capture_source.Files(source => ReplaceInSecondHandler(source, before, after)));

        Result.Source.ShouldNotContain("capture Feed");
        Result.Source.ShouldContain("reaction");
        Result.Source.ShouldContain("file Sales/Orders/ReceiveOrders/Feed.cs");
        AssertDocument();
    }

    static string ReplaceInSecondHandler(string source, string before, string after)
    {
        var start = source.IndexOf("OnLabelled(", StringComparison.Ordinal);
        var tail = source[start..];
        tail.ShouldContain(before);
        return source[..start] + tail.Replace(before, after, StringComparison.Ordinal);
    }

    static IEnumerable<SemanticSlice> Flatten(SemanticFeature feature) => feature.Slices.Concat(feature.Features.SelectMany(Flatten));
}
