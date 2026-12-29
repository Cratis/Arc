// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0037;

public class when_read_model_reads_the_http_context
{
    [Fact] async Task should_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using Cratis.Arc.Queries.ModelBound;

namespace Microsoft.AspNetCore.Http
{
    public interface IHttpContextAccessor { }
}

namespace TestNamespace
{
    [ReadModel]
    public record Author(string Name)
    {
        public static Author Get({|#0:Microsoft.AspNetCore.Http.IHttpContextAccessor|} accessor) => new(""x"");
    }
}",
        VerifyCS.Diagnostic("ARC0037")
            .WithSeverity(DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("IHttpContextAccessor"));
}
