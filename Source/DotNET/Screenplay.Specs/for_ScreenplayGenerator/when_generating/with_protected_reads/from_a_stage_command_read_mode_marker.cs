// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads;

public class from_a_stage_command_read_mode_marker : a_generated_document
{
    [Theory]
    [InlineData("Cratis.Screenplay.CommandReadMode", "protected", false, false, true)]
    [InlineData("Cratis.Screenplay.CommandReadMode", "protected", true, false, false)]
    [InlineData("Cratis.Screenplay.CommandReadMode", "Protected", false, false, false)]
    [InlineData("Cratis.Screenplay.CommandReadMode", "protected|other", false, false, false)]
    [InlineData("Cratis.Screenplay.OtherMode", "protected", false, false, false)]
    [InlineData("Cratis.Screenplay.CommandReadMode", "protected", false, true, false)]
    public void should_state_only_the_exact_admitted_application_mode(string key, string value, bool capped, bool lookalike, bool expected)
    {
        var attribute = lookalike ? "Lookalike.AssemblyMetadataAttribute" : "global::System.Reflection.AssemblyMetadataAttribute";
        var source = $$"""
                [assembly: {{attribute}}("{{key}}", "{{value}}")]
                namespace Lookalike
                {
                    public sealed class AssemblyMetadataAttribute(string key, string value) : System.Attribute
                    {
                        public string Key { get; } = key;
                        public string Value { get; } = value;
                    }
                }
                """;
        Generate(new ScreenplayOptions { MaximumExecutableModelVersion = capped ? SemanticVersion.V24 : null }, ("GeneratedCommands/CommandReadMode.cs", source));

        AssertDocument();
        Bound.Value!.Model.Application.CommandReadMode.ShouldEqual(expected ? SemanticCommandReadMode.Protected : null);
    }
}
