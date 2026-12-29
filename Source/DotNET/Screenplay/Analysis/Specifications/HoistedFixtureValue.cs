// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Follows a fixture value from its use to the single initializer of the static readonly field naming it.
/// </summary>
internal static class HoistedFixtureValue
{
    /// <summary>Finds the initializer a use states, or keeps the use.</summary>
    /// <param name="use">The authored use.</param>
    /// <param name="expected">The type receiving the value.</param>
    /// <param name="model">The semantic model of the use.</param>
    /// <returns>The initializer, or the original use when the field does not prove one.</returns>
    /// <remarks>
    /// Enumerations are left to <see cref="RenderedEnumInitializer"/>, which only reads them in a proved scenario.
    /// </remarks>
    internal static ExpressionSyntax Of(ExpressionSyntax use, ITypeSymbol expected, SemanticModel model)
    {
        var name = use;
        while (name is ParenthesizedExpressionSyntax parenthesized)
        {
            name = parenthesized.Expression;
        }

        if (name is not IdentifierNameSyntax ||
            Required(expected).TypeKind == TypeKind.Enum ||
            model.GetSymbolInfo(name).Symbol is not IFieldSymbol { IsStatic: true, IsReadOnly: true } field ||
            model.GetEnclosingSymbol(name.SpanStart)?.ContainingType is not { } fixture ||
            RenderedFieldInitializer.Read(field, fixture, model.Compilation) is not { } initializer ||
            initializer.SyntaxTree != use.SyntaxTree ||
            Rounds(field.Type, expected) ||
            (CollectionElements.ElementOf(field.Type) is not null && !IsOnlyStated(field, fixture, model)))
        {
            return use;
        }

        return initializer;
    }

    /// <summary>Gets the type a present value of an optional type has.</summary>
    /// <param name="type">The declared type.</param>
    /// <returns>The type without its optionality.</returns>
    internal static ITypeSymbol Required(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var underlying] }
            ? underlying
            : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

    /// <summary>
    /// Proves nothing changes the elements of a collection, which a readonly field does not prevent.
    /// </summary>
    /// <param name="field">The field holding the collection.</param>
    /// <param name="fixture">The type declaring the field.</param>
    /// <param name="model">The semantic model of the use.</param>
    /// <returns>True when every use constructs a value from the collection or compares it.</returns>
    static bool IsOnlyStated(IFieldSymbol field, INamedTypeSymbol fixture, SemanticModel model) =>
        field.DeclaredAccessibility == Accessibility.Private &&
        fixture.DeclaringSyntaxReferences.All(reference =>
        {
            var root = reference.GetSyntax();
            var declaring = root.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(root.SyntaxTree);
            return root.DescendantNodes().OfType<IdentifierNameSyntax>()
                .Where(name => name.Identifier.ValueText == field.Name && SymbolEqualityComparer.Default.Equals(declaring.GetSymbolInfo(name).Symbol, field))
                .All(name => IsStated(name, declaring));
        });

    static bool IsStated(IdentifierNameSyntax name, SemanticModel model) =>
        name.Parent is ArgumentSyntax { Parent.Parent: BaseObjectCreationExpressionSyntax or InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SequenceEqual" } } } argument &&
        model.GetOperation(argument) is IArgumentOperation { Parameter.Type: { } received } &&
        IsReadOnly(received);

    /// <summary>Checks that what receives a collection cannot change its elements, which an array or a list could.</summary>
    static bool IsReadOnly(ITypeSymbol received) => received.OriginalDefinition.SpecialType is
        SpecialType.System_Collections_Generic_IEnumerable_T or
        SpecialType.System_Collections_Generic_IReadOnlyCollection_T or
        SpecialType.System_Collections_Generic_IReadOnlyList_T;

    /// <summary>Checks whether the field stored a rounded number, which its initializer does not show.</summary>
    static bool Rounds(ITypeSymbol stored, ITypeSymbol expected) =>
        Required(stored).SpecialType is SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal &&
        !SymbolEqualityComparer.Default.Equals(Required(stored), Required(expected));
}
