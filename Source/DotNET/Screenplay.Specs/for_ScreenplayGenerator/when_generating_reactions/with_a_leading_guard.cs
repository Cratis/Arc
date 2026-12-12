// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating_reactions;

public class with_a_leading_guard : a_filtered_application
{
    [Theory]
    [InlineData("if (!(@event.Country == \"NO\")) return null;", "where country == \"NO\"")]
    [InlineData("if (@event.Country == \"NO\") return null;", "where country != \"NO\"")]
    [InlineData("var Country = @event.Country; if (!(Country == \"NO\" || Country == \"SE\")) return null;", "where country == \"NO\" or country == \"SE\"")]
    public void should_recover_the_guard_as_a_reaction_condition(string guard, string expected)
    {
        Generate(guard);

        Result.Source.ShouldContain("produces Greeting");
        Result.Source.ShouldContain(expected);
        Result.Source.ShouldNotContain("file Authors/Welcoming/Welcoming.cs");
        Result.Diagnostics.ShouldBeEmpty();
        AssertDocument();
    }

    [Theory]
    [InlineData("if (!(@event.Country == \"NO\" || @event.Name == \"a\" && @event.Name == \"b\")) return null;")]
    [InlineData("if (!(@event.Country == \"NO\" || @event.Name == \"a\") || @event.Name == \"b\") return null;")]
    [InlineData("if (@event.Name.Length == 0) return null;")]
    [InlineData("if (@event.Country is null) return null;")]
    [InlineData("if (string.IsNullOrEmpty(@event.Country)) return null;")]
    [InlineData("if (Check(@event.Country)) return null;")]
    [InlineData("if (@event.Country == \"NO\") return null; else Mutate();")]
    [InlineData("if (@event.Country == \"NO\") { Mutate(); return null; }")]
    [InlineData("if (@event.Country == \"NO\") return null; Mutate();")]
    [InlineData("if (@event.Country == \"NO\") return null; if (@event.Name == \"a\") return null;")]
    [InlineData("if (context.Occurred < System.DateTimeOffset.UtcNow) return null;")]
    public void should_keep_code_when_the_guard_is_not_a_pure_condition(string guard)
    {
        Generate(guard);

        Result.Source.ShouldNotContain("produces Greeting");
        Result.Source.ShouldContain("file Authors/Welcoming/Welcoming.cs");
        AssertDocument();
    }

    [Fact]
    public void should_keep_code_when_more_than_one_handler_observes_the_event()
    {
        GenerateFilteredWith("""
            [EventType]
            public record Greeting(string Name);

            public class Welcomer : IReactor
            {
                public global::System.Collections.Generic.IEnumerable<object>? Welcome(AuthorRegistered @event, EventContext context)
                {
                    if (@event.Country == "NO") return null;
                    return [new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(@event.Country, new Greeting(@event.Name))];
                }

                public global::System.Collections.Generic.IEnumerable<object>? Again(AuthorRegistered @event) => null;
            }
            """);

        Result.Source.ShouldNotContain("where country");
        AssertDocument();
    }

    [Fact]
    public void should_leave_a_reaction_without_a_guard_unconditional()
    {
        Generate(string.Empty);

        Result.Source.ShouldContain("produces Greeting");
        Result.Source.ShouldNotContain("where");
        AssertDocument();
    }

    void Generate(string guard) => GenerateFilteredWith($$"""
        [EventType]
        public record Greeting(string Name);

        public class Welcomer : IReactor
        {
            public global::System.Collections.Generic.IEnumerable<object>? Welcome(AuthorRegistered @event, EventContext context)
            {
                {{guard}}
                return [new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(@event.Country, new Greeting(@event.Name))];
            }

            static bool Check(string value) => value.Length > 0;

            static void Mutate() { }
        }
        """);
}
