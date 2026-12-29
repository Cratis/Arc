// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0036;

public class when_query_has_seven_arguments
{
    [Fact] async Task should_not_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using Cratis.Arc.Queries.ModelBound;

namespace TestNamespace
{
    [ReadModel]
    public record Author(string Name)
    {
        public static Author Search(string name, string country, int from, int to, bool active, System.DateOnly born, string[] genres) => new(name);
    }
}");
}
