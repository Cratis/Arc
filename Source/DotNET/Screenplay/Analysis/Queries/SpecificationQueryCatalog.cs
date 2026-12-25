// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Queries;

/// <summary>
/// Catalogues every query the application itself declares, for matching a generated specification's call against.
/// </summary>
/// <remarks>
/// Only queries the application declares - never a specification project - are catalogued. A specification calling
/// a lookalike declared only where specifications live is calling something the application never serves, and the
/// call is left unmatched rather than admitted on the strength of a name alone.
/// </remarks>
public static class SpecificationQueryCatalog
{
    /// <summary>
    /// Builds the catalog of every query an application declares.
    /// </summary>
    /// <param name="context">The analyzed source context.</param>
    /// <returns>The catalog, one entry per declared query.</returns>
    public static IReadOnlyList<Entry> From(DotNetAnalysisContext context) =>
        From(context.Projects
            .Where(project => project.Role == DotNetProjectRole.Application)
            .Select(project => ArtifactCatalog.From(project.Compilation)));

    /// <summary>
    /// Builds the catalog of every query the given catalogues declare.
    /// </summary>
    /// <param name="catalogs">The catalogues of the compilations whose queries are catalogued, each taken as the application's own.</param>
    /// <returns>The catalog, one entry per declared query.</returns>
    /// <remarks>
    /// When the generator is handed bare compilations there is no role to tell a specification project from an
    /// application project, so every compilation is taken as the application's own - the same view the rest of that
    /// analysis has, which reads queries from every compilation it is handed.
    /// </remarks>
    internal static IReadOnlyList<Entry> From(IEnumerable<ArtifactCatalog> catalogs) =>
        [.. catalogs
            .SelectMany(catalog => catalog.Types)
            .Where(QueryReader.IsReadModel)
            .SelectMany(readModel => QueryReader.MethodsOf(readModel)
                .Select(method => new Entry(readModel, method, DotNetMethodSignatures.From(method))))];

    /// <summary>
    /// Represents one exact query the application declares.
    /// </summary>
    /// <param name="ReadModel">The read model exposing it.</param>
    /// <param name="Method">The exact application method.</param>
    /// <param name="Signature">The exact cross-compilation signature.</param>
    public sealed record Entry(INamedTypeSymbol ReadModel, IMethodSymbol Method, DotNetMethodSignature Signature)
    {
        /// <summary>
        /// Determines whether a method a specification calls is this query.
        /// </summary>
        /// <param name="candidate">The called method, as the specification's own compilation sees it.</param>
        /// <returns><see langword="true"/> when both are the same declaration.</returns>
        /// <remarks>
        /// Projects that load their packages separately see the same declaration through different symbols, so the
        /// declaring assembly and the declaration identify the query rather than the symbols themselves.
        /// </remarks>
        internal bool IsDeclarationOf(IMethodSymbol candidate) =>
            candidate.OriginalDefinition is var declaration &&
            declaration.GetDocumentationCommentId() is { } identity &&
            string.Equals(identity, Method.OriginalDefinition.GetDocumentationCommentId(), StringComparison.Ordinal) &&
            declaration.ContainingAssembly.Identity.Equals(Method.ContainingAssembly.Identity);
    }
}
