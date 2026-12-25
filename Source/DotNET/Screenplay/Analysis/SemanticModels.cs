// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Types;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis;

/// <summary>
/// Resolves the semantic model of a syntax tree, whichever project of the application it was written in.
/// </summary>
/// <param name="compilations">The compilations being analyzed, ordered.</param>
/// <remarks>
/// A compilation answers only for the trees it was built from and throws for any other, so reading a declaration
/// through the wrong one is not a wrong answer but a crash. Nearly every declaration is read through the compilation
/// that catalogued it, and for those this is that compilation. The exception is a body reached from another body: a
/// command handing its work to an aggregate root written in the project below it reads a behavior whose source
/// belongs to that project, which is exactly the shape a layered application takes.
/// <para>
/// A tree belonging to none of them is a project the caller did not hand over. Nothing is returned rather than
/// something being guessed, and the caller says what was lost.
/// </para>
/// </remarks>
public class SemanticModels(IReadOnlyList<Compilation> compilations)
{
    readonly Dictionary<SyntaxTree, SemanticModel?> _models = [];
    ProtectedConcepts? _protectedConcepts;

    /// <summary>
    /// Gets the compilations being analyzed.
    /// </summary>
    internal IReadOnlyList<Compilation> Compilations => compilations;

    /// <summary>Gets the policy for marked scenario values.</summary>
    internal MarkedScenarioValues? MarkedScenarioValues { get; set; }

    /// <summary>
    /// Gets the concepts marked as personal or secret data across the analyzed projects.
    /// </summary>
    internal ProtectedConcepts ProtectedConcepts => _protectedConcepts ??= new(this);

    /// <summary>
    /// Resolves the semantic model a syntax tree is read through.
    /// </summary>
    /// <param name="tree">The tree to read.</param>
    /// <returns>The <see cref="SemanticModel"/>, or <see langword="null"/> when no project holds the tree.</returns>
    public SemanticModel? For(SyntaxTree tree)
    {
        if (_models.TryGetValue(tree, out var cached))
        {
            return cached;
        }

        foreach (var compilation in compilations)
        {
            if (compilation.ContainsSyntaxTree(tree))
            {
                return _models[tree] = compilation.GetSemanticModel(tree);
            }
        }

        return _models[tree] = null;
    }

    /// <summary>
    /// Finds a method's source declaration across the analyzed projects, including metadata project references.
    /// </summary>
    /// <param name="method">The method as seen by the consuming compilation.</param>
    /// <returns>The source method from its owning assembly, or null when that source was not analyzed.</returns>
    internal IMethodSymbol? SourceOf(IMethodSymbol method)
    {
        if (method.OriginalDefinition.GetDocumentationCommentId() is not { } identity)
        {
            return null;
        }

        return compilations.Where(compilation => compilation.Assembly.Identity.Equals(method.ContainingAssembly.Identity))
            .SelectMany(compilation => DocumentationCommentId.GetSymbolsForDeclarationId(identity, compilation))
            .OfType<IMethodSymbol>().FirstOrDefault(candidate =>
                candidate.DeclaringSyntaxReferences.Length > 0 &&
                candidate.ContainingAssembly.Identity.Equals(method.ContainingAssembly.Identity));
    }

    /// <summary>
    /// Resolves a metadata type to its authored declaration when that assembly is being analyzed too.
    /// </summary>
    /// <param name="type">The source or metadata type.</param>
    /// <returns>The matching source declaration, or the original type when its source is unavailable.</returns>
    internal INamedTypeSymbol SourceOf(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length > 0 || type.OriginalDefinition.GetDocumentationCommentId() is not { } identity)
        {
            return type;
        }

        return compilations.Where(compilation => compilation.Assembly.Identity.Equals(type.ContainingAssembly.Identity))
            .SelectMany(compilation => DocumentationCommentId.GetSymbolsForDeclarationId(identity, compilation))
            .OfType<INamedTypeSymbol>().FirstOrDefault(candidate =>
                candidate.DeclaringSyntaxReferences.Length > 0 && DeclaredTypeIdentity.IsSame(candidate, type)) ?? type;
    }
}
