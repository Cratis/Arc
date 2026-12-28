// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Resolves the origins kept on the model to the subjects and source ranges of the projects declaring them.
/// </summary>
/// <param name="projects">The projects the declarations live in.</param>
/// <remarks>
/// It is also the authority on the ranges it hands out: each is taken from an authored syntax tree of a project the
/// caller supplied, and no other range is accepted.
/// </remarks>
internal sealed class SourceDeclarations(IReadOnlyList<DotNetProjectCompilation> projects) : ISourceAuthorityValidator
{
    readonly HashSet<SourceRange> _ranges = [];

    /// <inheritdoc/>
    public bool IsAuthoritative(SourceRange source) => _ranges.Contains(source);

    /// <summary>
    /// Gets the subject of a declaration.
    /// </summary>
    /// <param name="origin">Where the declaration was recovered from.</param>
    /// <returns>The subject, or <see langword="null"/> when no supplied project holds the declaration.</returns>
    public SubjectId? SubjectOf(SourceOrigin origin) => ProjectOf(origin) is not { } project
        ? null
        : SymbolOf(origin, project) switch
        {
            INamedTypeSymbol type => project.SubjectForType(type),
            IMethodSymbol method => project.SubjectForMethod(method),
            _ => null
        };

    /// <summary>
    /// Gets the identity of the command or read model a specification runs.
    /// </summary>
    /// <param name="specification">Where the specification was recovered from.</param>
    /// <returns>The kind and target type, or <see langword="null"/> when not uniquely recovered.</returns>
    public (ArtifactKind Kind, ITypeSymbol Symbol)? TargetOf(SourceOrigin specification)
    {
        if (ProjectOf(specification) is not { } project || SymbolOf(specification, project) is not INamedTypeSymbol type)
        {
            return null;
        }

        var steps = SpecificationMembers.StepsOf(type);

        return (SpecificationMembers.CommandOf(steps), SpecificationMembers.ReadModelOf(steps)) switch
        {
            ({ } command, null) => (ArtifactKind.Command, command),
            (null, { } readModel) => (ArtifactKind.ReadModel, readModel),
            _ => null
        };
    }

    /// <summary>
    /// Determines whether a declaration is the target type, including when referenced from another compilation.
    /// </summary>
    /// <param name="origin">Where the candidate was declared.</param>
    /// <param name="target">The exact target type of the specification.</param>
    /// <returns>Whether the candidate matches the target's declaration identity and assembly.</returns>
    public bool Matches(SourceOrigin origin, ITypeSymbol target) =>
        origin.Identity is { } identity && identity == target.GetDocumentationCommentId() &&
        ProjectOf(origin) is { } project && project.Compilation.Assembly.Identity.Equals(target.ContainingAssembly?.Identity);

    /// <summary>
    /// Gets the source range of a declaration.
    /// </summary>
    /// <param name="origin">Where the declaration was recovered from.</param>
    /// <returns>The range, or <see langword="null"/> when the source has no path that is safe to report.</returns>
    /// <remarks>
    /// A project without a source root leaves absolute paths as they are. Those name a machine rather than the
    /// source, so the declaration is reported without its range.
    /// </remarks>
    public SourceRange? RangeOf(SourceOrigin origin)
    {
        if (ProjectOf(origin) is not { } project ||
            project.SourceContext?.Files.ContainsKey(origin.Tree!) == false ||
            DotNetSource.RangeForProject(Location.Create(origin.Tree!, origin.Span), project) is not { } range ||
            !IsPortable(range.Path))
        {
            return null;
        }

        _ranges.Add(range);

        return range;
    }

    static bool IsPortable(string path) =>
        path == path.Trim() &&
        path.IsNormalized(NormalizationForm.FormC) &&
        !path.Any(character => character is '\\' or ':' || char.IsControl(character)) &&
        !path.Split('/').Any(segment => segment.Length == 0 ||
            string.Equals(segment, ".", StringComparison.Ordinal) || string.Equals(segment, "..", StringComparison.Ordinal));

    static ISymbol? SymbolOf(SourceOrigin origin, DotNetProjectCompilation project)
    {
        var semantics = project.Compilation.GetSemanticModel(origin.Tree!);

        return origin.Tree!.GetRoot().FindNode(origin.Span)
            .DescendantNodesAndSelf(node => node.Span.Contains(origin.Span))
            .Where(node => node.Span == origin.Span)
            .Select(node => semantics.GetDeclaredSymbol(node))
            .Where(symbol => symbol is not null && symbol.GetDocumentationCommentId() == origin.Identity)
            .Take(2)
            .ToArray() is [var symbol] ? symbol : null;
    }

    DotNetProjectCompilation? ProjectOf(SourceOrigin origin) =>
        origin.Tree is { } tree && projects.Where(project => project.Compilation.ContainsSyntaxTree(tree)).Take(2).ToArray() is [var project]
            ? project
            : null;
}
