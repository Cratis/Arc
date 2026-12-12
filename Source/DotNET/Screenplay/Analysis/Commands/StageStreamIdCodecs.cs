// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Identifies Stage's scalar codecs by their rendered declarations rather than trusting a helper's name.
/// </summary>
internal static class StageStreamIdCodecs
{
    static readonly MethodDeclarationSyntax _text = Parse(
        "internal static bool TryText(string value, out string formatted)",
        "{",
        "    formatted = string.Empty;",
        "    if (value.Length == 0) return false;",
        "    for (var index = 0; index < value.Length; index++)",
        "    {",
        "        if (!char.IsSurrogate(value[index])) continue;",
        "        if (char.IsHighSurrogate(value[index]) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))",
        "        {",
        "            index++;",
        "        }",
        "        else",
        "        {",
        "            return false;",
        "        }",
        "    }",
        "    if (!value.IsNormalized(NormalizationForm.FormC)) return false;",
        "    formatted = value;",
        "    return true;",
        "}");

    static readonly MethodDeclarationSyntax _integer = Parse(
        "internal static bool TryInteger(long value, out string formatted)",
        "{",
        "    formatted = string.Empty;",
        "    if (value < -9007199254740991L || value > 9007199254740991L) return false;",
        "    formatted = value.ToString(CultureInfo.InvariantCulture);",
        "    return true;",
        "}");

    static readonly MethodDeclarationSyntax _uuid = Parse(
        "internal static string Uuid(Guid value) => value.ToString(\"D\", CultureInfo.InvariantCulture);");

    static readonly MethodDeclarationSyntax _composite = Parse(
        "internal static string Composite(params string[] parts) => string.Join('|', Enumerable.Select(parts, part => part.Replace(\"%\", \"%25\", StringComparison.Ordinal).Replace(\"|\", \"%7C\", StringComparison.Ordinal)));");

    /// <summary>
    /// Proves that the call binds to Stage's scalar codec in this application's generated namespace.
    /// </summary>
    /// <param name="method">The bound method.</param>
    /// <param name="model">The model binding the route call.</param>
    /// <param name="command">The command owning the call.</param>
    /// <param name="sources">The namespace of the selected event source definition.</param>
    /// <returns>Whether the helper declaration and its operations match Stage's codec.</returns>
    internal static bool Matches(IMethodSymbol method, SemanticModel model, INamedTypeSymbol command, INamespaceSymbol sources)
    {
        if (method.ContainingType is not { Name: "StreamIds", IsStatic: true, DeclaredAccessibility: Accessibility.Internal, ContainingType: null } helper ||
            !InApplication(helper, command, sources))
        {
            return false;
        }
        if (method.DeclaringSyntaxReferences is not [var reference] || !model.Compilation.ContainsSyntaxTree(reference.SyntaxTree) ||
            reference.GetSyntax() is not MethodDeclarationSyntax declaration)
        {
            return false;
        }

        var expected = method.Name switch
        {
            "TryText" => _text,
            "TryInteger" => _integer,
            "Uuid" => _uuid,
            "Composite" => _composite,
            _ => null
        };
        return expected is not null && SyntaxFactory.AreEquivalent(expected, new FrameworkNames().Visit(declaration)) &&
            UsesFrameworkMembers(declaration, model.Compilation.GetSemanticModel(reference.SyntaxTree));
    }

    static bool InApplication(INamedTypeSymbol helper, INamedTypeSymbol command, INamespaceSymbol sources)
    {
        if (helper.ContainingNamespace is not { Name: "GeneratedEventSources", ContainingNamespace.IsGlobalNamespace: false } generated ||
            !SymbolEqualityComparer.Default.Equals(helper.ContainingAssembly, command.ContainingAssembly))
        {
            return false;
        }

        var root = $"{generated.ContainingNamespace.ToDisplayString()}.";
        return sources.ToDisplayString().StartsWith(root, StringComparison.Ordinal) && command.ContainingNamespace.ToDisplayString().StartsWith(root, StringComparison.Ordinal);
    }

    static bool UsesFrameworkMembers(MethodDeclarationSyntax declaration, SemanticModel model) =>
        declaration.DescendantNodes().OfType<InvocationExpressionSyntax>().All(call => IsFrameworkCall(model.GetSymbolInfo(call).Symbol)) &&
        declaration.DescendantNodes().OfType<MemberAccessExpressionSyntax>().All(member => IsFrameworkValue(member, model));

    static bool IsFrameworkCall(ISymbol? symbol) => symbol is IMethodSymbol { ContainingType: { } owner } &&
        (owner.SpecialType is SpecialType.System_String or SpecialType.System_Char or SpecialType.System_Int64 || owner.Is("System.Guid") || owner.Is("System.Linq.Enumerable"));

    static bool IsFrameworkValue(MemberAccessExpressionSyntax member, SemanticModel model) => member.Name.Identifier.ValueText switch
    {
        "FormC" => model.GetSymbolInfo(member).Symbol?.ContainingType.Is("System.Text.NormalizationForm") == true,
        "Ordinal" => model.GetSymbolInfo(member).Symbol?.ContainingType.Is("System.StringComparison") == true,
        "InvariantCulture" => model.GetSymbolInfo(member).Symbol?.ContainingType.Is("System.Globalization.CultureInfo") == true,
        _ => true
    };

    static MethodDeclarationSyntax Parse(params string[] declaration) => (MethodDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration(string.Join('\n', declaration))!;

    /// <summary>Matches the qualified framework names Stage emits when it cannot use imports.</summary>
    sealed class FrameworkNames : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node) =>
            node.ToString() == "global::System.Guid" ? node.Right : base.VisitQualifiedName(node);

        public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) => node.ToString() switch
        {
            "global::System.Text.NormalizationForm" or "global::System.Globalization.CultureInfo" or "global::System.Linq.Enumerable" or "global::System.StringComparison" => node.Name,
            _ => base.VisitMemberAccessExpression(node)
        };
    }
}
