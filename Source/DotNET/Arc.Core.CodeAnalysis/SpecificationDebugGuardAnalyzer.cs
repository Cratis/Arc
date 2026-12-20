// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Cratis.Arc.CodeAnalysis;

/// <summary>
/// Opt-in analyzer requiring a complete <c>#if DEBUG</c> guard around specification files compiled into a shipping assembly.
/// </summary>
/// <remarks>
/// A file is a specification file when a directory segment of its path matches a configured pattern, or when it declares a
/// type deriving from <c>Cratis.Specifications.Specification</c>. Dedicated specification projects are exempt.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class SpecificationDebugGuardAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Analyzer config option holding <c>;</c> or <c>,</c> separated directory name patterns (<c>*</c> wildcard).</summary>
    public const string PathPatternsOption = "arc_spec_debug_guard_path_patterns";

    /// <summary>Analyzer config option; when <see langword="true"/> the project is a dedicated specification project and exempt.</summary>
    public const string DedicatedProjectOption = "arc_spec_debug_guard_dedicated_project";

    const string DefaultPathPatterns = "for_*;Specs";
    const string SpecificationNamespace = "Cratis.Specifications";
    const string SpecificationName = "Specification";
    const string DebugSymbol = "DEBUG";

    static readonly string[] _exemptAssemblySuffixes = [".Specs", ".Specifications", ".Tests", ".Test"];

    static readonly string[] _testFrameworkAssemblies =
    [
        "xunit.core",
        "xunit.v3.core",
        "nunit.framework",
        "Microsoft.VisualStudio.TestPlatform.TestFramework",
        "MSTest.TestFramework",
        "TUnit.Core"
    ];

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [DiagnosticDescriptors.ARC0033_SpecificationDebugGuard];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (IsDedicatedSpecificationProject(start.Compilation))
            {
                return;
            }

            var assemblyName = start.Compilation.AssemblyName ?? string.Empty;
            start.RegisterSemanticModelAction(ctx => AnalyzeTree(ctx, assemblyName));
        });
    }

    static bool IsDedicatedSpecificationProject(Compilation compilation)
    {
        var name = compilation.AssemblyName ?? string.Empty;
        foreach (var suffix in _exemptAssemblySuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            if (Array.IndexOf(_testFrameworkAssemblies, reference.Name) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    static void AnalyzeTree(SemanticModelAnalysisContext context, string assemblyName)
    {
        var tree = context.SemanticModel.SyntaxTree;
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree);

        if (options.TryGetValue(DedicatedProjectOption, out var dedicated) &&
            string.Equals(dedicated.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var root = tree.GetRoot(context.CancellationToken);
        var patterns = options.TryGetValue(PathPatternsOption, out var configured) && !string.IsNullOrWhiteSpace(configured)
            ? configured
            : DefaultPathPatterns;

        if (!MatchesPath(tree.FilePath, patterns) &&
            !DeclaresSpecification(context.SemanticModel, root, context.CancellationToken) &&
            !DeclaresSpecificationInOtherConfiguration(context.SemanticModel, root, context.CancellationToken))
        {
            return;
        }

        if (HasCompleteDebugGuard(root))
        {
            return;
        }

        var location = root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.GetLocation()
            ?? root.GetFirstToken(includeZeroWidth: false).GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.ARC0033_SpecificationDebugGuard,
            location,
            System.IO.Path.GetFileName(tree.FilePath),
            assemblyName));
    }

    static bool MatchesPath(string filePath, string patterns)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        var segments = filePath.Replace('\\', '/').Split(['/'], StringSplitOptions.RemoveEmptyEntries);
        var patternList = patterns.Split([';', ','], StringSplitOptions.RemoveEmptyEntries);

        // The last segment is the file name, not a directory.
        for (var i = 0; i < segments.Length - 1; i++)
        {
            foreach (var pattern in patternList)
            {
                if (WildcardMatch(pattern.Trim(), segments[i]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    static bool WildcardMatch(string pattern, string value)
    {
        if (pattern.Length == 0)
        {
            return false;
        }

        var parts = pattern.Split('*');
        if (parts.Length == 1)
        {
            return string.Equals(pattern, value, StringComparison.OrdinalIgnoreCase);
        }

        if (!value.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase) ||
            !value.EndsWith(parts[parts.Length - 1], StringComparison.OrdinalIgnoreCase) ||
            parts[0].Length + parts[parts.Length - 1].Length > value.Length)
        {
            return false;
        }

        var position = parts[0].Length;
        var limit = value.Length - parts[parts.Length - 1].Length;
        for (var i = 1; i < parts.Length - 1; i++)
        {
            var index = value.IndexOf(parts[i], position, StringComparison.OrdinalIgnoreCase);
            if (index < 0 || index + parts[i].Length > limit)
            {
                return false;
            }

            position = index + parts[i].Length;
        }

        return true;
    }

    /// <summary>
    /// Looks for a specification declared only in the other configuration (Debug when analyzing Release and vice versa), so a
    /// file identified by its specification type is analyzed the same way in both.
    /// </summary>
    /// <param name="model">The semantic model of the analyzed configuration.</param>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the other configuration declares a specification.</returns>
    static bool DeclaresSpecificationInOtherConfiguration(SemanticModel model, SyntaxNode root, CancellationToken cancellationToken)
    {
        var tree = root.SyntaxTree;
        if (!root.ContainsDirectives || tree.Options is not CSharpParseOptions parseOptions)
        {
            return false;
        }

        var symbols = parseOptions.PreprocessorSymbolNames.ToList();
        if (!symbols.Remove(DebugSymbol))
        {
            symbols.Add(DebugSymbol);
        }

        var other = CSharpSyntaxTree.ParseText(tree.GetText(cancellationToken), parseOptions.WithPreprocessorSymbols(symbols), tree.FilePath, cancellationToken);
        var compilation = model.Compilation.ReplaceSyntaxTree(tree, other);
#pragma warning disable RS1030 // The other configuration's tree is not part of the analyzed compilation, so no semantic model for it is provided.
        var otherModel = compilation.GetSemanticModel(other);
#pragma warning restore RS1030
        return DeclaresSpecification(otherModel, other.GetRoot(cancellationToken), cancellationToken);
    }

    static bool DeclaresSpecification(SemanticModel model, SyntaxNode root, CancellationToken cancellationToken)
    {
        foreach (var declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol symbol)
            {
                continue;
            }

            for (var baseType = symbol.BaseType; baseType is not null; baseType = baseType.BaseType)
            {
                var definition = baseType.OriginalDefinition;
                if (definition.Name == SpecificationName &&
                    definition.ContainingNamespace?.ToDisplayString() == SpecificationNamespace)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// A complete guard is a single top-level <c>#if DEBUG</c> without <c>#else</c>/<c>#elif</c> whose <c>#endif</c> closes the file,
    /// with no code outside it, active or inactive. This is evaluated on directives and on disabled text as well as active tokens,
    /// so it gives the same answer for Debug and Release compilations.
    /// </summary>
    /// <param name="root">The syntax tree root.</param>
    /// <returns>True when the guard is complete.</returns>
    static bool HasCompleteDebugGuard(SyntaxNode root)
    {
        var tokens = root.DescendantTokens().Where(t => !t.IsKind(SyntaxKind.EndOfFileToken)).ToList();
        var first = root.DescendantTrivia(descendIntoTrivia: false)
            .Where(t => t.IsDirective)
            .Select(t => t.GetStructure())
            .FirstOrDefault(d => d is IfDirectiveTriviaSyntax);

        if (first is null)
        {
            // Nothing to ship when the file has no code at all.
            return tokens.Count == 0;
        }

        if (first is not IfDirectiveTriviaSyntax ifDirective || !IsDebugCondition(ifDirective.Condition))
        {
            return false;
        }

        var related = ifDirective.GetRelatedDirectives();
        if (related.Count != 2 || related[related.Count - 1] is not EndIfDirectiveTriviaSyntax endIf)
        {
            return false;
        }

        bool IsOutside(TextSpan span) => span.End <= ifDirective.SpanStart || span.Start >= endIf.Span.End;

        // Inactive source outside the guard is disabled text in one configuration and code in another, so it counts as code.
        // Directives split disabled text into fragments, also inside a block comment, so the fragments are checked together.
        var disabledOutside = string.Concat(root.DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia) && IsOutside(t.Span))
            .Select(t => t.ToFullString()));
        var hasDisabledCodeOutside = disabledOutside.Length > 0 && !IsWhitespaceOrComments(disabledOutside);

        return !hasDisabledCodeOutside && !tokens.Exists(t => IsOutside(t.Span));
    }

    static bool IsWhitespaceOrComments(string text)
    {
        // Leading trivia parsing stops at the first token, so any code leaves part of the text unparsed.
        var trivia = SyntaxFactory.ParseLeadingTrivia(text);
        return trivia.FullSpan.Length == text.Length && trivia.All(t =>
            t.IsKind(SyntaxKind.WhitespaceTrivia) ||
            t.IsKind(SyntaxKind.EndOfLineTrivia) ||
            t.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
            t.IsKind(SyntaxKind.MultiLineCommentTrivia) ||
            t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
            t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    }

    static bool IsDebugCondition(ExpressionSyntax condition) =>
        condition is IdentifierNameSyntax identifier && string.Equals(identifier.Identifier.ValueText, DebugSymbol, StringComparison.Ordinal);
}
