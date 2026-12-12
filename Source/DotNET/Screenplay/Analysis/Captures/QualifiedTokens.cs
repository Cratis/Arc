// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Captures;

/// <summary>
/// Reads the tokens of a syntax node with every type name spelled fully qualified, whatever imports spell it shorter.
/// </summary>
/// <remarks>
/// A name is only qualified when it binds to a type in a namespace, so a name that binds to another type than the
/// one a template names differs from it, and a name that does not bind stays as written and never matches.
/// C# keyword type aliases (<see langword="object"/>, <see langword="string"/>, ...) are replaced by their <c>global::System</c> names,
/// which is the only rewrite of a token that is not a name. A type the node declares is named as the template names
/// it, relative to itself, so it is left as written.
/// </remarks>
static class QualifiedTokens
{
    static readonly Dictionary<string, string> _keywords = new()
    {
        ["object"] = "Object",
        ["string"] = "String",
        ["bool"] = "Boolean",
        ["byte"] = "Byte",
        ["sbyte"] = "SByte",
        ["short"] = "Int16",
        ["ushort"] = "UInt16",
        ["int"] = "Int32",
        ["uint"] = "UInt32",
        ["long"] = "Int64",
        ["ulong"] = "UInt64",
        ["float"] = "Single",
        ["double"] = "Double",
        ["decimal"] = "Decimal",
        ["char"] = "Char"
    };

    /// <summary>
    /// Gets the tokens of a node with its type names fully qualified.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="model">The <see cref="SemanticModel"/> binding the node, or <see langword="null"/> for source that is already qualified.</param>
    /// <returns>The token texts.</returns>
    internal static List<string> Of(SyntaxNode node, SemanticModel? model)
    {
        var tokens = new List<string>();
        Emit(node, model, node is TypeDeclarationSyntax ? model?.GetDeclaredSymbol(node) : null, tokens);
        return tokens;
    }

    static void Emit(SyntaxNode node, SemanticModel? model, ISymbol? declared, List<string> tokens)
    {
        if (node is PredefinedTypeSyntax predefined && _keywords.TryGetValue(predefined.Keyword.Text, out var system))
        {
            AddText($"global::System.{system}", tokens);
            return;
        }

        if (model is not null && TypeOf(node, model) is { } type && !SymbolEqualityComparer.Default.Equals(type, declared) && SimpleNameOf(node) is { } simple)
        {
            var container = type.ContainingNamespace;
            AddText(container.IsGlobalNamespace ? "global::" : $"global::{container.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)}.", tokens);
            tokens.Add(type.Name);
            if (simple is GenericNameSyntax generic)
            {
                Emit(generic.TypeArgumentList, model, declared, tokens);
            }

            return;
        }

        foreach (var child in node.ChildNodesAndTokens())
        {
            if (child.IsToken)
            {
                tokens.Add(child.AsToken().Text);
            }
            else
            {
                Emit(child.AsNode()!, model, declared, tokens);
            }
        }
    }

    static void AddText(string text, List<string> tokens)
    {
        var parsed = SyntaxFactory.ParseTokens(text).Where(token => !token.IsKind(SyntaxKind.EndOfFileToken));
        tokens.AddRange(parsed.Select(token => token.Text));
    }

    static INamedTypeSymbol? TypeOf(SyntaxNode node, SemanticModel model)
    {
        if (node is IdentifierNameSyntax { IsVar: true } or not (NameSyntax or MemberAccessExpressionSyntax))
        {
            return null;
        }

        var symbol = model.GetSymbolInfo(node).Symbol;
        var type = symbol switch
        {
            INamedTypeSymbol named => named,
            IMethodSymbol { MethodKind: MethodKind.Constructor } constructor when node.Parent is AttributeSyntax attribute && attribute.Name == node => constructor.ContainingType,
            _ => null
        };

        // A nested type keeps its written form, so only a type directly in a namespace is qualified.
        return type is { ContainingType: null, ContainingNamespace: not null } ? type : null;
    }

    static SimpleNameSyntax? SimpleNameOf(SyntaxNode node) => node switch
    {
        QualifiedNameSyntax qualified => qualified.Right,
        AliasQualifiedNameSyntax aliased => aliased.Name,
        MemberAccessExpressionSyntax access => access.Name,
        SimpleNameSyntax simple => simple,
        _ => null
    };
}
