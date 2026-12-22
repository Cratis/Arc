// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Types;

/// <summary>
/// Knows which values are marked as personal or secret data.
/// </summary>
/// <param name="models">The models of every analyzed project.</param>
/// <remarks>
/// A concept is protected when it is marked on its type, on a base type, or on any member using it in any analyzed
/// project.
/// </remarks>
internal class ProtectedConcepts(SemanticModels models)
{
    static readonly string[] _markings =
    [
        WellKnownTypeNames.PiiAttribute,
        WellKnownTypeNames.EncryptedAttribute,
        WellKnownTypeNames.NotAuditedAttribute
    ];

    INamedTypeSymbol[]? _memberMarked;

    /// <summary>
    /// Determines whether a concept is protected.
    /// </summary>
    /// <param name="concept">The source or metadata type of the concept.</param>
    /// <returns>True when the concept is protected.</returns>
    public bool Contains(INamedTypeSymbol concept)
    {
        var declared = models.SourceOf(concept);

        return IsMarkedType(declared) ||
            (_memberMarked ??= ReadMemberMarked()).Any(marked => DeclaredTypeIdentity.IsSame(marked, declared));
    }

    /// <summary>
    /// Determines whether the value of a property is protected.
    /// </summary>
    /// <param name="property">The property holding the value.</param>
    /// <returns>True when the property is marked, or the concept it carries is protected.</returns>
    public bool Protects(IPropertySymbol property) =>
        models.SourceOf(property.ContainingType).GetMembers(property.Name).OfType<IPropertySymbol>().Append(property).Any(IsMarkedMember) ||
        (UnderlyingTypes.Of(property.Type) is INamedTypeSymbol carried && Contains(carried));

    static bool IsMarkedMember(IPropertySymbol property) => _markings.Any(marking => MemberAttributes.Has(property, marking));

    static bool IsMarkedType(INamedTypeSymbol concept)
    {
        for (INamedTypeSymbol? type = concept; type is not null; type = type.BaseType)
        {
            if (_markings.Any(marking => type.HasAttribute(marking)))
            {
                return true;
            }
        }

        return false;
    }

    static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceOrTypeSymbol scope)
    {
        if (scope is INamedTypeSymbol { DeclaringSyntaxReferences.Length: > 0 } type)
        {
            yield return type;
        }

        var children = scope is INamespaceSymbol space
            ? space.GetNamespaceMembers().Concat<INamespaceOrTypeSymbol>(space.GetTypeMembers())
            : scope.GetTypeMembers();
        foreach (var nested in children.SelectMany(SourceTypes))
        {
            yield return nested;
        }
    }

    static IEnumerable<INamedTypeSymbol> TypesCarriedBy(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => TypesCarriedBy(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.SelectMany(TypesCarriedBy).Prepend(named),
        _ => []
    };

    INamedTypeSymbol[] ReadMemberMarked() =>
    [
        .. models.Compilations
            .SelectMany(compilation => SourceTypes(compilation.Assembly.GlobalNamespace))
            .SelectMany(type => type.GetMembers().OfType<IPropertySymbol>().Concat(type.DeclaredProperties()))
            .Where(IsMarkedMember)
            .SelectMany(property => TypesCarriedBy(property.Type).Concat(TypesCarriedBy(UnderlyingTypes.Of(property.Type))))
            .Where(type => type.FindBase(WellKnownTypeNames.ConceptAs) is not null)
            .Select(models.SourceOf)
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
    ];
}
