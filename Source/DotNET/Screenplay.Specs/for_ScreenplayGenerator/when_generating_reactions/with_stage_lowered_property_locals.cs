// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions;

public class with_stage_lowered_property_locals : a_filtered_application
{
    [Fact]
    public void should_recover_a_reaction_from_unchanged_property_locals_and_a_returned_envelope()
    {
        Generate("var Name = @event.Name; var Country = @event.Country;", "new Greeting(Name)", "Country");

        Result.Source.ShouldContain("produces Greeting");
        Result.Source.ShouldContain("for country");
        Result.Source.ShouldContain("name = name");
        Result.Source.ShouldNotContain("file Authors/Welcoming/Welcoming.cs");
        Result.Source.ShouldNotContain("requirementId");
        Result.Diagnostics.ShouldBeEmpty();
        AssertDocument();
    }

    [Theory]
    [InlineData("var Name = @event.Name; Name = \"x\";")]
    [InlineData("var Name = @event.Name; Name += \"x\";")]
    [InlineData("var Name = @event.Name; Mutate(ref Name);")]
    [InlineData("var Name = @event.Name; var other = Name; Name = other;")]
    [InlineData("var Name = Normalize(@event.Name);")]
    [InlineData("var Name = @event.Name.Trim();")]
    [InlineData("var Name = @event.Name; Console.WriteLine(Name);")]
    [InlineData("var Name = @event.Name; if (Name.Length == 0) return null;")]
    [InlineData("var Name = @event.Name; var f = () => Name;")]
    [InlineData("var Name = @event.Name; var Name2 = @event.Name; Name2 += \"x\";")]
    public void should_keep_code_when_a_local_is_changed_or_anything_else_runs(string prologue)
    {
        GenerateNameOnly(prologue);

        Result.Source.ShouldNotContain("produces Greeting");
        Result.Source.ShouldContain("file Authors/Welcoming/Welcoming.cs");
        Result.Diagnostics.ShouldBeEmpty();
        AssertDocument();
    }

    [Fact]
    public void should_keep_code_when_a_guard_precedes_the_returned_envelope()
    {
        GenerateNameOnly("var Name = @event.Name; if (!(Name.Length > 0)) return null;");

        Result.Source.ShouldNotContain("produces Greeting");
        Result.Source.ShouldContain("file Authors/Welcoming/Welcoming.cs");
        AssertDocument();
    }

    [Fact]
    public void should_keep_code_when_a_local_reads_another_parameter()
    {
        GenerateNameOnly("var Name = context.CorrelationId.ToString();");

        Result.Source.ShouldNotContain("produces Greeting");
        Result.Source.ShouldContain("file Authors/Welcoming/Welcoming.cs");
        AssertDocument();
    }

    void GenerateNameOnly(string prologue) => Generate(prologue, "new Greeting(Name)", "@event.Country");

    void Generate(string prologue, string payload, string destination) => GenerateFilteredWith($$"""
        [EventType]
        public record Greeting(string Name);

        public class Welcomer : IReactor
        {
            public global::System.Collections.Generic.IEnumerable<object>? Welcome(AuthorRegistered @event, EventContext context)
            {
                {{prologue}}
                return [new global::Cratis.Chronicle.EventSequences.EventForEventSourceId({{destination}}, {{payload}})];
            }

            static string Normalize(string value) => value;

            static void Mutate(ref string value) => value += "x";
        }
        """);
}
