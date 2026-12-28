// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_event_source_identity_metadata : a_generated_document
{
    const string Definition = """
        namespace V8.EventSources;

        [global::Cratis.Chronicle.EventSources.EventSourceAttribute("Stored|Account%7C")]
        [global::Cratis.Chronicle.EventSources.EventStreamAttribute(AccountEventSource.Base)]
        [global::Cratis.Chronicle.EventSources.EventStreamAttribute(AccountEventSource.Ledger)]
        [global::Cratis.Chronicle.EventSources.EventStreamAttribute(AccountEventSource.Periods)]
        [global::Cratis.Chronicle.EventSources.EventStreamAttribute(AccountEventSource.Unkeyed)]
        public class AccountEventSource : global::Cratis.Chronicle.EventSources.IEventSource
        {
            public const string Base = "Base";
            public const string Ledger = "Stored|Ledger%7C";
            public const string Periods = "Periods";
            public const string Unkeyed = "Unkeyed";
        }
        """;

    const string Key = """
        namespace V8.Common;

        public record Key(long Value) : global::Cratis.Concepts.ConceptAs<long>(Value);
        """;

    [Fact]
    public void should_retain_typed_and_unkeyed_declarations_even_when_no_route_uses_them()
    {
        const string metadata = """
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.EventSourceIdentifierType", "Stored%7CAccount%257C|string")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base|string")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Stored%7CLedger%257C|global::V8.Common.Key")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdParts", "Stored%7CAccount%257C|Periods|period|account")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdPartTypes", "Stored%7CAccount%257C|Periods|global::System.Guid|string")]
            """;
        Generate(("EventSources/AccountEventSource.cs", Definition), ("EventSources/AccountEventSource.IdentityTypes.cs", metadata), ("Common/Key.cs", Key));

        AssertDocument();
        var application = Bound.Value!.Model.Application;
        var source = application.EventSources.Single();
        var text = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text);
        var uuid = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Uuid);
        source.Name.ShouldEqual("Account");
        source.SourceKind.ShouldEqual("Stored|Account%7C");
        source.IdentifierType.ShouldEqual(text);
        var streams = source.Streams.ToDictionary(stream => stream.Name);
        streams.Keys.Order(StringComparer.Ordinal).ShouldEqual(["Base", "Ledger", "Periods", "Unkeyed"]);
        streams["Base"].StreamIdType.ShouldEqual(text);
        streams["Ledger"].StreamKind.ShouldEqual("Stored|Ledger%7C");
        streams["Ledger"].StreamIdType.ShouldEqual(SemanticTypeReference.ForConcept(application.Concepts.Single(concept => concept.Name == "Key").Id));
        streams["Periods"].StreamIdParts.Select(part => (part.Name, part.Type)).ShouldEqual([("period", uuid), ("account", text)]);
        streams["Unkeyed"].StreamIdType.ShouldBeNull();
        streams["Unkeyed"].StreamIdParts.ShouldBeEmpty();
    }

    [Fact]
    public void should_retain_the_declared_source_despite_conflicting_production_routes()
    {
        const string metadata = """
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.EventSourceIdentifierType", "StoredAccount|string")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|Notes|string")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|StoredLedger|global::Routes.Common.Key")]
            [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "StoredAccount|UUIDs|global::System.Guid")]
            """;
        Generate([.. StageEventRoutesV8.ScalarSources, ("Routes/EventSources/AccountEventSource.IdentityTypes.cs", metadata)]);

        AssertPartialDocument();
        var application = Bound.Value!.Model.Application;
        var source = application.EventSources.Single();
        source.Name.ShouldEqual("Account");
        source.Streams.Single(stream => stream.Name == "Ledger").StreamIdType.ShouldEqual(
            SemanticTypeReference.ForConcept(application.Concepts.Single(concept => concept.Name == "Key").Id));
        var commands = application.Modules.SelectMany(module => module.Features).SelectMany(CommandsIn).ToDictionary(command => command.Name);
        commands["Input"].Route.ShouldNotBeNull();
        commands["Input"].Produces.Single().Route.ShouldBeNull();
        commands["Negative"].Produces.Any(production => production.Route is not null).ShouldBeFalse();
    }

    [Theory]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base|string|extra")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base|global::Missing.Key")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base|long")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Unknown|string")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdParts", "Stored%7CAccount%257C|Periods|period|account")]
    [InlineData("System.Reflection", "Cratis.Screenplay.StreamIdPartTypes", "Stored%7CAccount%257C|Periods|global::System.Guid|string")]
    [InlineData("Lookalike", "Cratis.Screenplay.StreamIdType", "Stored%7CAccount%257C|Base|string")]
    public void should_not_treat_unproven_metadata_as_a_declaration(string attributeNamespace, string key, string value)
    {
        var metadata = $$"""
            [assembly: global::{{attributeNamespace}}.AssemblyMetadataAttribute("{{key}}", "{{value}}")]
            namespace Lookalike;
            public sealed class AssemblyMetadataAttribute(string key, string value) : System.Attribute
            {
                public string Key { get; } = key;
                public string Value { get; } = value;
            }
            """;
        Generate(("EventSources/AccountEventSource.cs", Definition), ("EventSources/AccountEventSource.IdentityTypes.cs", metadata));

        AssertDocument();
        Bound.Value!.Model.Application.EventSources.ShouldBeEmpty();
    }

    static IEnumerable<SemanticCommand> CommandsIn(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Commands).Concat(feature.Features.SelectMany(CommandsIn));
}
