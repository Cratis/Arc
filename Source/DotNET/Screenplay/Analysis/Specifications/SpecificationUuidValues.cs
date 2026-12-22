// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads exact UUID values and determines whether they are marked as personal or secret data.
/// </summary>
internal static class SpecificationUuidValues
{
    /// <summary>
    /// Reads a statable UUID without disclosing it in a diagnostic.
    /// </summary>
    /// <param name="expression">The authored expression stating the value.</param>
    /// <param name="property">The property receiving the value.</param>
    /// <param name="model">The semantic model of the expression.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>The canonical UUID, if proven, and whether the value is protected.</returns>
    internal static (string? Uuid, bool IsProtected) Read(ExpressionSyntax expression, IPropertySymbol property, SemanticModel model, SemanticModels models) =>
        Read(expression, property, property.Type, model, models);

    /// <summary>
    /// Reads a UUID assigned to a property or to an element of a collection property.
    /// </summary>
    /// <param name="expression">The authored expression stating the value.</param>
    /// <param name="property">The scalar or collection property receiving the value.</param>
    /// <param name="type">The type of the property or collection element.</param>
    /// <param name="model">The semantic model of the expression.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>The canonical UUID, if proven, and whether the value is protected.</returns>
    internal static (string? Uuid, bool IsProtected) Read(ExpressionSyntax expression, IPropertySymbol property, ITypeSymbol type, SemanticModel model, SemanticModels models)
    {
        if (!UuidComparisonOperands.IsUuid(type) ||
            UuidComparisonOperands.Literal(MappingSourceReader.Unwrap(expression), model, models) is not { } uuid)
        {
            return (null, false);
        }

        // The value can be constructed through a protected concept even when the property receiving it is not one.
        var protectedConcepts = models.ProtectedConcepts;
        var isProtected = protectedConcepts.Protects(property) ||
            expression.DescendantNodesAndSelf().OfType<ExpressionSyntax>()
                .Select(node => model.GetTypeInfo(node).Type)
                .OfType<INamedTypeSymbol>()
                .Any(protectedConcepts.Contains);
        return (uuid, isProtected);
    }
}
