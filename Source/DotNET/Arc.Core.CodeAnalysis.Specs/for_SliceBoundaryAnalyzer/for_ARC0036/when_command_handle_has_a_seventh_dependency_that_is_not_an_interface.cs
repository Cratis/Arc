// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0036;

public class when_command_handle_has_a_seventh_dependency_that_is_not_an_interface
{
    [Theory]
    [InlineData("Clock g")]
    [InlineData("System.Collections.Generic.IEnumerable<IA> g")]
    public async Task should_report_diagnostic(string parameter) => await VerifyCS.VerifyAnalyzerAsync(
        $$"""
using Cratis.Arc.Commands.ModelBound;

namespace TestNamespace
{
    public interface IA { } public interface IB { } public interface IC { } public interface ID { }
    public interface IE { } public interface IF { }
    public class Clock { }

    [Command]
    public record RegisterAuthor(string Name)
    {
        public void {|#0:Handle|}(IA a, IB b, IC c, ID d, IE e, IF f, {{parameter}})
        {
        }
    }
}
""",
        VerifyCS.Diagnostic("ARC0036")
            .WithSeverity(DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("Command handler", "Handle", "7", "6"));
}
