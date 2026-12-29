// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0035;

public class when_read_model_creates_a_scope
{
    [Fact] async Task should_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using System;
using Cratis.Arc.Queries.ModelBound;

namespace Microsoft.Extensions.DependencyInjection
{
    public interface IServiceScopeFactory { }
}

namespace TestNamespace
{
    [ReadModel]
    public record Author(string Name)
    {
        public static Author Get({|#0:Microsoft.Extensions.DependencyInjection.IServiceScopeFactory|} factory) => new(""x"");
    }
}",
        VerifyCS.Diagnostic("ARC0035")
            .WithSeverity(DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("IServiceScopeFactory"));
}
