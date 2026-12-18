// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Chronicle.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static Cratis.Arc.Chronicle.CodeAnalysis.for_NullableCommandEventReturnAnalyzer.given.nullable_event_source;

namespace Cratis.Arc.Chronicle.CodeAnalysis.for_NullableCommandEventReturnAnalyzer;

public class when_the_handler_is_inherited_from_a_source_reference
{
    [Theory]
    [InlineData("E? Handle() => null;", 1)]
    [InlineData("E Handle() { if (DateTime.UtcNow.Ticks > 0) return new E(); return new E(); }", 0)]
    public async Task should_analyze_the_signature_without_failing(string handler, int expected)
    {
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        var parent = (await TestProject.CreateProject(Preamble + "public record Parent { public " + handler + " }").GetCompilationAsync(cancellationToken))!
            .WithAssemblyName("InheritedHandlers");
        var compilation = (await TestProject.CreateProject("using Cratis.Arc.Commands.ModelBound; [Command] public record C : Parent;").GetCompilationAsync(cancellationToken))!
            .AddReferences(parent.ToMetadataReference());
        compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var failures = new List<Exception>();
        var options = new CompilationWithAnalyzersOptions(new AnalyzerOptions([]), (exception, _, _) => failures.Add(exception), concurrentAnalysis: false, logAnalyzerExecutionTime: false);

        var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new NullableCommandEventReturnAnalyzer()), options).GetAnalyzerDiagnosticsAsync(cancellationToken);

        failures.ShouldBeEmpty();
        diagnostics.Count(diagnostic => diagnostic.Id == "ARCCHR0015").ShouldEqual(expected);
    }
}
