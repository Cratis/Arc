// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_declared_scalar_command_routes : a_generated_document
{
    const string IdentityTypes = """
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.EventSourceIdentifierType", "StoredAccount|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|Notes|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|StoredLedger|global::Routes.Common.Key")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|UUIDs|global::System.Guid")]
        """;

    static readonly ScreenplayOptions _options = new() { Domain = "M", Module = "M", SegmentsToSkip = 1 };

    [Theory]
    [InlineData("Guarded")]
    [InlineData("Text")]
    public void should_recover_the_checked_text_command_route(string name)
    {
        Generate(_options, Sources());
        var command = AssertRoute(name, "Notes");
        var text = command.Properties.Single(property => property.Name == "text");
        Target(command.Route!.StreamId).ShouldEqual(text.Id);
    }

    [Theory]
    [InlineData("Input", "Ledger")]
    [InlineData("UUID", "UUIDs")]
    public void should_recover_the_command_route_of_an_integer_or_uuid_input(string name, string stream)
    {
        Generate(_options, Sources());
        var command = AssertRoute(name, stream);
        var key = command.Properties.Single(property => property.Name == "key");
        Target(command.Route!.StreamId).ShouldEqual(key.Id);
    }

    [Fact]
    public void should_leave_no_unreadable_route_in_the_rendered_application()
    {
        Generate(_options, Sources());
        AssertDocument();
        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain(ScreenplayDiagnosticCodes.EventSourceNotRepresentable);
        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain(ScreenplayDiagnosticCodes.UnreadableCommandRoute);
    }

    [Theory]
    [InlineData("Positive", 9007199254740991L)]
    [InlineData("Negative", -9007199254740991L)]
    [InlineData("PositiveAdjacent", 9007199254740990L)]
    [InlineData("NegativeAdjacent", -9007199254740990L)]
    public void should_recover_the_exact_whole_number_instead_of_text(string name, long number)
    {
        Generate(_options, Sources());
        var command = AssertRoute(name, "Ledger");
        var literal = Assert.IsType<SemanticValueExpression>(command.Route!.StreamId);
        Assert.IsType<SemanticNumberValue>(literal.Value).Value.ShouldEqual(number);
    }

    [Theory]
    [InlineData("Guarded", "TryText(Text, out var streamIdPart0)", "TryText(Text.Trim(), out var streamIdPart0)")]
    [InlineData("Guarded", "ValidationResult.Error(Text.Length == 0 ?", "ValidationResult.Error(Text.Length == 1 ?")]
    [InlineData("Guarded", "new EventForEventSourceId(Id, new Recorded(\"other\"))", "new EventForEventSourceId(Text, new Recorded(\"other\"))")]
    [InlineData("Input", "TryInteger(Key.Value, out var streamIdPart0)", "TryInteger(Key.Value + 1, out var streamIdPart0)")]
    [InlineData("UUID", "StreamIds.Uuid(Key)", "StreamIds.Uuid(Guid.Empty)")]
    [InlineData("Positive", "\"9007199254740991\"", "\"09007199254740991\"")]
    [InlineData("Positive", "\"9007199254740991\"", "\"9007199254740992\"")]
    [InlineData("Positive", "\"9007199254740991\"", "\"+9007199254740991\"")]
    public void should_keep_the_existing_refusal_when_the_envelope_does_not_prove_the_route(string name, string original, string replacement)
    {
        Generate(_options, [.. Sources().Select(source => (source.Path, source.Text.Replace(original, replacement, StringComparison.Ordinal)))]);
        AssertPartialDocument();
        var command = Command(name);
        command.Route.ShouldBeNull();
        command.Destination.ShouldBeNull();
        command.Produces.Single().Destination.ShouldBeNull();
        command.Properties.Any(property => property.IsIdentifier).ShouldBeFalse();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableCommandRoute &&
            (diagnostic.Location == "Routes.M.F.S" || diagnostic.Location.EndsWith($".{name}", StringComparison.Ordinal))).ShouldBeTrue();
    }

    static (string Path, string Text)[] Sources() =>
    [
        .. StageEventRoutesV8.ScalarSources.Select(source => (source.Path, WithRenderedTextFailures(source.Text))),
        ("Routes/EventSources/AccountEventSource.IdentityTypes.cs", IdentityTypes)
    ];

    static string WithRenderedTextFailures(string source) => source
        .Replace("Error(\"Stream id property 'Text'", "Error(Text.Length == 0 ? \"A stream id text literal cannot be empty.\" : \"Stream id property 'Text'", StringComparison.Ordinal)
        .Replace("Error(\"Stream id property 'Text_'", "Error(Text_.Length == 0 ? \"A stream id text literal cannot be empty.\" : \"Stream id property 'Text_'", StringComparison.Ordinal);

    static SemanticId Target(SemanticExpression? expression) => Assert.IsType<SemanticResolvedExpression>(expression).Target;

    SemanticCommand AssertRoute(string name, string stream)
    {
        var command = Command(name);
        var account = Bound.Value!.Model.Application.EventSources.Single(source => source.Name == "Account");
        command.Route!.Source.ShouldEqual(account.Id);
        command.Route.Stream.ShouldEqual(account.Streams.Single(candidate => candidate.Name == stream).Id);
        var id = command.Properties.Single(property => property.Name == "id");
        id.IsIdentifier.ShouldBeTrue();
        command.Destination!.Type.ShouldEqual(id.Type);
        Target(command.Destination.Value).ShouldEqual(id.Id);
        var production = command.Produces.Single();
        production.Route.ShouldBeNull();
        Target(production.Destination).ShouldEqual(id.Id);
        return command;
    }

    SemanticCommand Command(string name) => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Single(command => command.Name == name);
}
