// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0037;

public class when_endpoint_reads_the_http_context
{
    [Fact] async Task should_not_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
namespace Microsoft.AspNetCore.Http
{
    public interface IHttpContextAccessor { }
}

namespace TestNamespace
{
    public class Endpoint
    {
        public void Map(Microsoft.AspNetCore.Http.IHttpContextAccessor accessor)
        {
        }
    }
}");
}
