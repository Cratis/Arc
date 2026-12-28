// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0036;

public class when_command_handle_has_six_parameters_and_a_token
{
    [Fact] async Task should_not_report_diagnostic() => await VerifyCS.VerifyAnalyzerAsync(@"
using System.Threading;
using Cratis.Arc.Commands.ModelBound;

namespace TestNamespace
{
    public interface IA { } public interface IB { } public interface IC { } public interface ID { }
    public interface IE { } public interface IF { }

    [Command]
    public record RegisterAuthor(string Name)
    {
        public void Handle(IA a, IB b, IC c, ID d, IE e, IF f, CancellationToken token = default)
        {
        }
    }
}");
}
