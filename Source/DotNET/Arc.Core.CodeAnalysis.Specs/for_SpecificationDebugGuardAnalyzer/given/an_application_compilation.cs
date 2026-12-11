// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Arc.CodeAnalysis.for_SpecificationDebugGuardAnalyzer.given;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class an_application_compilation : Specification
{
    protected const string FrameworkSource = "namespace Cratis.Specifications { public class Specification { } }";

    protected static async Task<ImmutableArray<Diagnostic>> Analyze(
        string path,
        string source,
        bool debug = false,
        string assemblyName = "MyApplication",
        IReadOnlyDictionary<string, string>? options = null,
        params MetadataReference[] extraReferences)
    {
        var parse = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: debug ? ["DEBUG"] : []);
        var trees = new[]
        {
            CSharpSyntaxTree.ParseText(source, parse, path),
            CSharpSyntaxTree.ParseText(FrameworkSource, parse, "/app/Framework.cs")
        };
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            .. extraReferences
        ];
        var compilation = CSharpCompilation.Create(assemblyName, trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("ARC0033", ReportDiagnostic.Warn)]));
        var provider = new Provider(options ?? new Dictionary<string, string>());
        var withAnalyzers = compilation.WithAnalyzers(
            [new SpecificationDebugGuardAnalyzer()],
            new AnalyzerOptions([], provider));
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync();
    }

    protected static MetadataReference ReferenceNamed(string assemblyName)
    {
        var compilation = CSharpCompilation.Create(assemblyName, [CSharpSyntaxTree.ParseText("public class Marker { }")], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var stream = new MemoryStream();
        compilation.Emit(stream).Success.ShouldBeTrue();
        stream.Position = 0;
        return MetadataReference.CreateFromStream(stream);
    }

    sealed class Provider(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => new Options(values);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options(values);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(values);
    }

    sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
        {
            var found = values.TryGetValue(key, out var v);
            value = v;
            return found;
        }
    }
}
