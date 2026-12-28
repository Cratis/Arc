// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents where in the source a part of the model was recovered from.
/// </summary>
/// <remarks>
/// Every origin equals every other, including the default one that knows nothing, so carrying it on a model record
/// changes neither what that record equals nor what is deduplicated or written.
/// </remarks>
internal readonly struct SourceOrigin : IEquatable<SourceOrigin>
{
    SourceOrigin(string identity, SyntaxTree tree, TextSpan span)
    {
        Identity = identity;
        Tree = tree;
        Span = span;
    }

    /// <summary>Gets the identity of the declaring symbol, or null when the origin is unknown.</summary>
    public string? Identity { get; }

    /// <summary>Gets the syntax tree holding the declaration, or null when the origin is unknown.</summary>
    public SyntaxTree? Tree { get; }

    /// <summary>Gets the span of the declaration within the tree.</summary>
    public TextSpan Span { get; }

    public static bool operator ==(SourceOrigin left, SourceOrigin right) => left.Equals(right);

    public static bool operator !=(SourceOrigin left, SourceOrigin right) => !left.Equals(right);

    /// <summary>
    /// Gets the origin of a symbol.
    /// </summary>
    /// <param name="symbol">The declaring symbol.</param>
    /// <returns>The origin of its first declaration by path and position, unknown when it has no source.</returns>
    public static SourceOrigin Of(ISymbol symbol)
    {
        var declaration = symbol.DeclaringSyntaxReferences
            .OrderBy(_ => _.SyntaxTree.FilePath, StringComparer.Ordinal)
            .ThenBy(_ => _.Span.Start)
            .FirstOrDefault();

        return declaration is null
            ? default
            : new(symbol.GetDocumentationCommentId() ?? symbol.ToDisplayString(), declaration.SyntaxTree, declaration.Span);
    }

    /// <inheritdoc/>
    public bool Equals(SourceOrigin other) => true;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SourceOrigin;

    /// <inheritdoc/>
    public override int GetHashCode() => 0;
}
