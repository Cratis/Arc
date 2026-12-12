// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Queries;

/// <summary>
/// Recovers only caller-supplied equality filters the executable query contract can represent.
/// </summary>
/// <param name="types">The registry naming the read model's property types.</param>
/// <param name="models">The models resolving source evidence, if available.</param>
/// <param name="diagnostics">Where omitted parameters are reported.</param>
internal sealed class QueryFilterReader(TypeRegistry types, SemanticModels? models, ScreenplayDiagnostics diagnostics)
{
    static readonly ScreenplayNaming _naming = new();

    /// <summary>Finds the unique property with the same emitted name as an argument.</summary>
    /// <param name="properties">The returned read model's declared properties.</param>
    /// <param name="parameter">The caller parameter.</param>
    /// <returns>The matching property, or null if there is no unique match.</returns>
    internal static IPropertySymbol? PropertyFor(IEnumerable<IPropertySymbol> properties, IParameterSymbol parameter)
    {
        var name = _naming.ToPropertyName(parameter.Name);
        return properties.Where(property => string.Equals(_naming.ToPropertyName(property.Name), name, StringComparison.Ordinal)).ToList()
            is [var property] ? property : null;
    }

    /// <summary>
    /// Reads proven filters in caller parameter order, keeping the key unless a lifted filter takes its place.
    /// </summary>
    /// <param name="method">The query method.</param>
    /// <param name="key">The candidate by parameter, if any.</param>
    /// <param name="location">Where omissions are reported.</param>
    /// <returns>The retained key and the proven scalar equality filters.</returns>
    internal (IParameterSymbol? Key, List<PropertyModel> Filters) Read(IMethodSymbol method, IParameterSymbol? key, string location)
    {
        var collection = false;
        var returned = UnderlyingTypes.Of(QueryReturnTypes.Unwrap(method.ReturnType, ref collection));
        var evidence = EvidenceOf(method);
        var properties = collection ? returned.DeclaredProperties().ToList() : [];
        var ambiguousNames = AmbiguousNamesOf(method);
        var filters = new List<PropertyModel>();

        foreach (var parameter in method.Parameters.Where(QueryReader.IsInput))
        {
            var isKey = SymbolEqualityComparer.Default.Equals(parameter, key);
            var filter = ambiguousNames.Contains(_naming.ToPropertyName(parameter.Name))
                ? null
                : ReadParameter(parameter, PropertyFor(properties, parameter), evidence, isKey);
            if (filter is not null)
            {
                filters.Add(filter);
                key = isKey ? null : key;
            }
            else if (!isKey)
            {
                diagnostics.Information(
                    ScreenplayDiagnosticCodes.UnmappableQuery,
                    $"The query '{method.Name}' parameter '{parameter.Name}' is not a proven same-named scalar equality filter on the returned collection, so its filter was left out",
                    location);
            }
        }

        return (key, filters);
    }

    static HashSet<string> AmbiguousNamesOf(IMethodSymbol method) => method.Parameters.Where(QueryReader.IsInput)
        .GroupBy(parameter => _naming.ToPropertyName(parameter.Name), StringComparer.Ordinal).Where(group => group.Count() > 1)
        .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);

    static bool HasNonNullDefault(IParameterSymbol parameter) => parameter.HasExplicitDefaultValue && parameter.ExplicitDefaultValue is not null;

    static bool SameType(ITypeSymbol left, ITypeSymbol right) => SymbolEqualityComparer.Default.Equals(UnderlyingTypes.Of(left), UnderlyingTypes.Of(right));

    static bool IsScalar(ITypeSymbol type)
    {
        var optional = false;
        var collection = false;
        var underlying = UnderlyingTypes.Of(type, ref optional, ref collection);

        return !collection && IsScalarValue(underlying);
    }

    static bool IsScalarValue(ITypeSymbol type) => type.TypeKind == TypeKind.Enum || type.FindBase(WellKnownTypeNames.ConceptAs) is not null ||
        (type is INamedTypeSymbol named && ScreenplayPrimitiveTypes.TryResolve(named.FullMetadataName(), out _));

    static bool IsRepresentable(IParameterSymbol parameter, IPropertySymbol property)
    {
        if (!IsScalar(property.Type))
        {
            return false;
        }

        if (!IsScalar(parameter.Type))
        {
            return false;
        }

        if (HasNonNullDefault(parameter))
        {
            return false;
        }

        return SameType(parameter.Type, property.Type);
    }

    static EqualityQueryFilter? ProofOf(IParameterSymbol parameter, IPropertySymbol property, Evidence evidence)
    {
        if (!IsRepresentable(parameter, property))
        {
            return null;
        }

        var proofs = evidence.Predicates.Select(predicate => new EqualityQueryFilter(evidence.Model, parameter))
            .Zip(evidence.Predicates, (proof, predicate) => proof.Matches(predicate, property) ? proof : null).OfType<EqualityQueryFilter>().ToList();
        return proofs is [var proof] && proof.HasOnlyProvenUses(evidence.Declaration) ? proof : null;
    }

    Evidence? EvidenceOf(IMethodSymbol method)
    {
        var declaration = method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (declaration is null || models?.For(declaration.SyntaxTree) is not { } model)
        {
            return null;
        }

        return new(declaration, model, QueryPredicates.Of(declaration, model).ToList());
    }

    PropertyModel? ReadParameter(IParameterSymbol parameter, IPropertySymbol? property, Evidence? evidence, bool isKey)
    {
        if (property is null || evidence is null)
        {
            return null;
        }

        if (isKey && !EqualityQueryFilter.CanLift(parameter.Type, property.Type))
        {
            return null;
        }

        var proof = ProofOf(parameter, property, evidence);
        return proof is not null && (!isKey || proof.LiftsInput)
            ? new(property.Name, types.ResolveCarried(property.Type) with { IsOptional = proof.Optional })
            : null;
    }

    sealed record Evidence(MethodDeclarationSyntax Declaration, SemanticModel Model, IReadOnlyList<LambdaExpressionSyntax> Predicates);
}
