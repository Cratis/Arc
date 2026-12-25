// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_authoring_only_constructs;

public class a_command_route : an_authoring_document
{
    void Because() => Generate(IdentifierSources.With("""
        [Command]
        [EventSourceType("Account", concurrency: true)]
        [EventStreamType("Transactions", concurrency: true)]
        public record RegisterAuthor(AuthorId AuthorId, string Month, string Name) : ICanProvideEventStreamId
        {
            public EventStreamId GetEventStreamId() => Month;
            public AuthorRegistered Handle() => new(Name);
        }
        """));

    [Fact] void should_declare_the_source_and_stream() => Result.Source.ShouldContain("eventsource Account");
    [Fact] void should_declare_the_identity_type() => Result.Source.ShouldContain("identifier AuthorId");
    [Fact] void should_declare_the_stream_id_type() => Result.Source.ShouldContain("streamId String");
    [Fact] void should_route_the_command() => Result.Source.ShouldContain("stream Account.Transactions");
    [Fact] void should_map_the_stream_id() => Result.Source.ShouldContain("streamId = month");
    [Fact] void should_keep_the_grammar_supported_source_flag() => Result.Source.ShouldContain("sourceType Account");
    [Fact] void should_keep_the_grammar_supported_stream_flag() => Result.Source.ShouldContain("streamType Transactions");
    [Fact] void should_preserve_only_authoring_legacy_concurrency() => Bound.Diagnostics.Where(diagnostic => diagnostic.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Code).ShouldContainOnly("PLAY0271");
    [Fact] void should_state_routing_by_default() => Off.Source.ShouldContain("eventsource Account");
    [Fact] void should_state_the_default_route_instead_of_legacy_concurrency() => Off.Source.ShouldNotContain("concurrency");
    [Fact] void should_only_warn_about_the_widened_scope_in_default_mode() => Off.Diagnostics.Where(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Code).ShouldContainOnly(ScreenplayDiagnosticCodes.EventSourceNotRepresentable);
    [Fact] void should_report_the_omitted_concurrency_dimensions() => Off.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.EventSourceNotRepresentable).Message.ShouldContain("concurrency dimensions [source type 'Account', stream type 'Transactions']");
    [Fact] void should_bind_the_default_document() => Off.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.DocumentDidNotBind).ShouldBeFalse();
}
