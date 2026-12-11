// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Arc.CodeAnalysis.for_MissingAuthorizationDecisionAnalyzer.given;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class an_application_source : Specification
{
    protected const string Usings = """
        using System.Collections.Generic;
        using Cratis.Arc.Authorization;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Arc.Queries.ModelBound;
        namespace Example;
        """;

    protected static async Task<string[]> Analyze(string source, bool enabled = true, string? extraSource = null, string? generatedSource = null, string generatedFileName = "Example.g.cs", bool markGeneratedInEditorConfig = false)
    {
        var text = Usings + "\n" + source + (extraSource is null ? string.Empty : "\n" + extraSource);
        var compilation = (await TestProject.CreateProject(text).GetCompilationAsync())!;
        if (generatedSource is not null)
        {
            compilation = compilation.AddSyntaxTrees(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(Usings + "\n" + generatedSource, new Microsoft.CodeAnalysis.CSharp.CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview), generatedFileName));
        }

        if (enabled)
        {
            compilation = compilation.WithOptions(compilation.Options.WithSpecificDiagnosticOptions(
                [new KeyValuePair<string, ReportDiagnostic>("ARC0034", ReportDiagnostic.Warn)]));
        }

        var diagnostics = await compilation.WithAnalyzers([new MissingAuthorizationDecisionAnalyzer()], new AnalyzerOptions([], new Provider(markGeneratedInEditorConfig ? generatedFileName : null))).GetAnalyzerDiagnosticsAsync();
        return [.. diagnostics.Select(_ => _.GetMessage()).Order(StringComparer.Ordinal)];
    }

    protected static string[] Reported(params string[] names) => [.. names.Order(StringComparer.Ordinal)];

    protected static string Command(string name) =>
        $"The command '{name}' does not declare an explicit authorization decision; declare one with [Authorize] or [AllowAnonymous] on it or on its type";

    protected static string Query(string name) =>
        $"The query method '{name}' does not declare an explicit authorization decision; declare one with [Authorize] or [AllowAnonymous] on it or on its type";

    sealed class Provider(string? generatedFile) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => new Options(false);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options(generatedFile is not null && string.Equals(tree.FilePath, generatedFile, StringComparison.Ordinal));

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(false);
    }

    sealed class Options(bool generated) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
        {
            value = generated && string.Equals(key, "generated_code", StringComparison.Ordinal) ? "true" : null;
            return value is not null;
        }
    }
}
