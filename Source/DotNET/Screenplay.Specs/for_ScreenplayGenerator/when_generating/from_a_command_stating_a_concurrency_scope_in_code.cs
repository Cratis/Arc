// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_command_stating_a_concurrency_scope_in_code : a_generated_document
{
    [Theory]
    [InlineData("new Cratis.Chronicle.EventSequences.Concurrency.ConcurrencyScope(Cratis.Chronicle.EventSequences.EventSequenceNumber.First)", 1)]
    [InlineData("Cratis.Chronicle.EventSequences.Concurrency.ConcurrencyScope.NotSet", 0)]
    public void should_warn_only_about_a_stated_scope(string scope, int warnings)
    {
        Generate((Analyzed.SlicePath, IdentifierSources.With($$"""
            [Command]
            public record RegisterAuthor(AuthorId AuthorId, string Name)
            {
                public AuthorRegistered Handle()
                {
                    var scope = {{scope}};
                    return new(Name);
                }
            }
            """)));

        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.EventSourceNotRepresentable &&
            diagnostic.Severity == ScreenplayDiagnosticSeverity.Warning).ShouldEqual(warnings);
    }
}
