// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Generation;

/// <summary>
/// Proves whether an event is produced by an exact model-bound command handler.
/// </summary>
static class ArcSpecificationEventPlacement
{
    /// <summary>
    /// Determines whether a command handler signature proves the event belongs to a StateChange slice.
    /// </summary>
    /// <param name="context">The analyzed source context.</param>
    /// <param name="eventType">The exact event type.</param>
    /// <returns><see langword="true"/> when one authored command handler returns the event.</returns>
    public static bool IsStateChangeEvent(DotNetAnalysisContext context, INamedTypeSymbol eventType) =>
        ProducersOf(context, eventType).Any();

    /// <summary>
    /// Finds every application command whose handler signature names the event, including those overriding its event source.
    /// </summary>
    /// <param name="context">The analyzed source context.</param>
    /// <param name="eventType">The exact event type.</param>
    /// <returns>The commands, each stated once.</returns>
    public static IEnumerable<INamedTypeSymbol> ProducersOf(DotNetAnalysisContext context, INamedTypeSymbol eventType) =>
        context.Projects
            .Where(project => project.Role == DotNetProjectRole.Application)
            .SelectMany(project => ArtifactCatalog.From(project.Compilation).Types)
            .Where(command => CommandReader.IsCommand(command) && command.GetMembers(CommandReader.HandleMethod)
                .OfType<IMethodSymbol>()
                .Where(method => method is { MethodKind: MethodKind.Ordinary, IsStatic: false })
                .SelectMany(method => HandlerBodies.EventTypesIn(method.ReturnType))
                .Any(produced => DeclaredTypeIdentity.IsSame(produced, eventType)))
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default);

    /// <summary>
    /// Finds every application command whose declaration constructs the event, whether or not its handler signature says so.
    /// </summary>
    /// <param name="context">The analyzed source context.</param>
    /// <param name="models">The semantic models resolving the declarations.</param>
    /// <param name="eventType">The exact event type.</param>
    /// <returns>The commands, each stated once.</returns>
    public static IEnumerable<INamedTypeSymbol> ConstructorsOf(DotNetAnalysisContext context, SemanticModels models, INamedTypeSymbol eventType) =>
        context.Projects
            .Where(project => project.Role == DotNetProjectRole.Application)
            .SelectMany(project => ArtifactCatalog.From(project.Compilation).Types)
            .Where(command => CommandReader.IsCommand(command) && command.DeclaringSyntaxReferences.Any(reference =>
                models.For(reference.SyntaxTree) is { } model &&
                reference.GetSyntax().DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>()
                    .Any(creation => model.GetTypeInfo(creation).Type is INamedTypeSymbol created && DeclaredTypeIdentity.IsSame(created, eventType))))
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default);
}
