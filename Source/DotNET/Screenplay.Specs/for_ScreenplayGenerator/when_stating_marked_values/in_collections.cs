// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_collections : a_generated_document
{
    const string Concept = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value);";
    const string Element = $"[new ProjectId({Parse})]";

    [Theory]
    [InlineData("List<ProjectId>", Element, Concept, "", true, Uuid)]
    [InlineData("List<ProjectId>", Element, Concept, Pii, false, Uuid)]
    [InlineData("List<string>", "[\"" + Text + "\"]", "", Encrypted, false, Text)]
    [InlineData("List<int>", "[471123]", "", NotAudited, false, "471123")]
    [InlineData("List<string>", "[]", "", Pii, false, "[]")]
    [InlineData("List<Guid>", "[" + Parse + "]", "", "", false, Uuid)]
    public void should_only_state_unmarked_and_supported_collections(string type, string expression, string declarations, string mark, bool written, string value)
    {
        Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut }, Command(type, expression, mark, declarations: declarations));

        Result.Source.Contains($"specification {Name}", StringComparison.Ordinal).ShouldEqual(written);
        if (written)
        {
            Result.Source.ShouldContain(value);
        }
        else
        {
            Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
        }
    }

    [Theory]
    [InlineData("List<ProjectId>", Element, Concept, Pii, Uuid)]
    [InlineData("List<string>", "[\"" + Text + "\"]", "", Encrypted, Text)]
    [InlineData("List<int>", "[471123]", "", NotAudited, "471123")]
    [InlineData("List<string>", "[]", "", Pii, "[]")]
    public void should_keep_marked_collections_when_requested(string type, string expression, string declarations, string mark, string value)
    {
        Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.Keep }, Command(type, expression, mark, declarations: declarations));

        Result.Source.ShouldContain($"specification {Name}");
        Result.Source.ShouldContain(value);
    }
}
