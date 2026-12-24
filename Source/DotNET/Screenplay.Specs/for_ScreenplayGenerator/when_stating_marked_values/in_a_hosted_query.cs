// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given.QueryOutcomeSources;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_a_hosted_query : a_generated_document
{
    [Theory]
    [InlineData(KeyQuery, InvalidKey, "InvoiceNumber Number)", "number", "A")]
    [InlineData(FilterQuery, InvalidFilter, "CustomerCode Customer,", "customer", "AB")]
    public void should_leave_out_queries_with_marked_properties(string query, string arguments, string property, string name, string value)
    {
        var sources = Sources(Scenario(query, arguments, Rejected)).Select(file =>
            (file.Path, file.Text.Replace(property, Mark(Pii) + property, StringComparison.Ordinal))).ToArray();
        Generate(new ScreenplayOptions { Module = "Billing", SegmentsToSkip = 1, MarkedScenarioValues = MarkedScenarioValues.LeaveOut }, sources);

        Result.Source.ShouldNotContain("specification ");
        Result.Source.ShouldNotContain($"\"{value}\"");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Message.Contains(name, StringComparison.Ordinal));
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains($"\"{value}\"", StringComparison.Ordinal));
    }
}
