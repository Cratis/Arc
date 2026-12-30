// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Recovers the authored name of a scenario a renderer placed in a folder carrying the scenario's own name.
/// </summary>
/// <remarks>
/// The rendered folder and class both say <c>when_</c> followed by the authored name, so joining them would say it twice.
/// The name does not depend on what the scenario states, because where it was placed already proves who named it.
/// </remarks>
internal static class RenderedSpecificationName
{
    const string Queried = "_is_queried";

    /// <summary>Gets the authored name of a rendered scenario.</summary>
    /// <param name="type">The concrete scenario type.</param>
    /// <returns>The authored name, or null when the placement is not rendered or the name is not unique in its slice.</returns>
    internal static string? Of(INamedTypeSymbol type) => IsRendered(type) ? Unique(type, type.Name) : null;

    /// <summary>Gets the authored name of a rendered query scenario, without the ending the renderer adds to it.</summary>
    /// <param name="type">The concrete scenario type.</param>
    /// <returns>The authored name, or null when the placement is not rendered or the name is not unique in its slice.</returns>
    internal static string? OfQuery(INamedTypeSymbol type)
    {
        if (!IsRendered(type))
        {
            return null;
        }

        if (!type.Name.EndsWith(Queried, StringComparison.Ordinal))
        {
            return Unique(type, type.Name);
        }

        // The command half of the same authored scenario is rendered without the ending and keeps the name.
        var authored = type.Name[..^Queried.Length];
        return !authored.Contains('_') || TypesBelow(SliceOf(type)).Any(candidate => candidate.Name == authored && IsRendered(candidate))
            ? Unique(type, type.Name)
            : Unique(type, authored);
    }

    /// <summary>Checks that the folder carrying the name of the scenario is directly in the slice.</summary>
    /// <param name="type">The concrete scenario type.</param>
    /// <param name="slice">The namespace of the slice the scenario specifies.</param>
    /// <returns>True when no other folder is between them, which would be part of the name.</returns>
    /// <remarks>The name is only proven to be unique directly in the slice.</remarks>
    internal static bool IsDirectlyIn(INamedTypeSymbol type, string slice) => SliceOf(type)?.ToDisplayString() == slice;

    /// <summary>Checks that a name joined from the folders below the slice holds only the folder and the scenario.</summary>
    /// <param name="type">The concrete scenario type.</param>
    /// <param name="placed">The name its placement gives the scenario.</param>
    /// <returns>True when the folder carrying the name of the scenario is directly in the slice.</returns>
    internal static bool IsPlacedDirectly(INamedTypeSymbol type, string placed) =>
        placed == $"{type.Name}_{type.Name}" &&
        SliceOf(type)?.Name != SpecificationPlacement.SharedContextSegment;

    static bool IsRendered(INamedTypeSymbol type) =>
        type.ContainingType is null &&
        type.ContainingNamespace.Name == type.Name &&
        type.Name.Split('_') is ["when", _, ..] words &&
        words.Skip(1).All(word => word.Length > 0 && word.All(character => character is >= 'a' and <= 'z'));

    static string? Unique(INamedTypeSymbol type, string rendered)
    {
        var naming = new ScreenplayNaming();
        var name = naming.ToDeclarationName(rendered["when_".Length..]);
        var slice = SliceOf(type);
        return TypesBelow(slice).Any(candidate => !SymbolEqualityComparer.Default.Equals(candidate, type) &&
            naming.ToDeclarationName(SpecificationPlacement.NameOf(candidate, slice.ToDisplayString())) == name)
                ? null
                : name;
    }

    static INamespaceSymbol SliceOf(INamedTypeSymbol type) => type.ContainingNamespace.ContainingNamespace;

    static IEnumerable<INamedTypeSymbol> TypesBelow(INamespaceSymbol space) =>
        space.GetTypeMembers().Concat(space.GetNamespaceMembers().SelectMany(TypesBelow));
}
