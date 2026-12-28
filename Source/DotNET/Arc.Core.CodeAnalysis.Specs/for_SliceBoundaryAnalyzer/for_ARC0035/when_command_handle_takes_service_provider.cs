// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0035;

public class when_command_handle_takes_service_provider
{
    [Fact] async Task should_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using Cratis.Arc.Commands.ModelBound;

namespace System
{
    public interface IServiceProvider { }
}

namespace TestNamespace
{
    [Command]
    public record RegisterAuthor(string Name)
    {
        public void Handle({|#0:System.IServiceProvider|} provider)
        {
        }
    }
}",
        VerifyCS.Diagnostic("ARC0035")
            .WithSeverity(DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("IServiceProvider"));
}
