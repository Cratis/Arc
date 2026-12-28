// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0036;

public class when_command_handle_has_seven_parameters
{
    [Fact] async Task should_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using Cratis.Arc.Commands.ModelBound;

namespace TestNamespace
{
    public interface IA { } public interface IB { } public interface IC { } public interface ID { }
    public interface IE { } public interface IF { } public interface IG { }

    [Command]
    public record RegisterAuthor(string Name)
    {
        public void {|#0:Handle|}(IA a, IB b, IC c, ID d, IE e, IF f, IG g)
        {
        }
    }
}",
        VerifyCS.Diagnostic("ARC0036")
            .WithSeverity(DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("Command handler", "Handle", "7", "6"));
}
