// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Reads only the exact long and decimal fixtures emitted by the renderer.</summary>
/// <param name="fixture">The fixture owning any held value.</param>
/// <param name="model">The semantic model of the fixture.</param>
internal sealed class RenderedNumericValues(INamedTypeSymbol fixture, SemanticModel model)
{
    readonly Dictionary<(decimal Number, SpecialType Type), bool> _admitted = [];

    /// <summary>Tests whether this is a numeric type in the captured rendered form.</summary>
    /// <param name="type">The fixture property type.</param>
    /// <returns>Whether the reader handles it.</returns>
    internal static bool Supports(ITypeSymbol type) => type.SpecialType is SpecialType.System_Int64 or SpecialType.System_Decimal;

    /// <summary>Tests for a direct numeric literal or its unary negation, without evaluating code.</summary>
    /// <param name="expression">The source expression.</param>
    /// <param name="expected">The exact numeric type.</param>
    /// <param name="model">The expression's semantic model.</param>
    /// <returns>The compiler's exact value, or null for a different shape.</returns>
    internal static decimal? DirectNumber(ExpressionSyntax expression, ITypeSymbol expected, SemanticModel model)
    {
        if (!IsLiteral(expression) || !HasType(expression, expected, model))
        {
            return null;
        }

        return model.GetConstantValue(expression).Value switch
        {
            long integer => integer,
            decimal fraction => fraction,
            _ => null
        };
    }

    /// <summary>Reads a direct literal or a single unchanged, fixture-owned static readonly field.</summary>
    /// <param name="expression">The original use.</param>
    /// <param name="expected">The expected exact CLR type.</param>
    /// <returns>The value if the executable specification retains it unchanged.</returns>
    internal RenderedNumericLiteral? Read(ExpressionSyntax expression, ITypeSymbol expected)
    {
        var value = MappingSourceReader.Unwrap(expression);
        if (!Supports(expected) || !HasType(value, expected, model))
        {
            return null;
        }

        var initializer = LiteralOrInitializer(value);
        var number = initializer is null ? null : DirectNumber(initializer, expected, model);
        return number is { } exact && Admits(exact, expected.SpecialType) ? new(exact) : null;
    }

    static bool HasType(ExpressionSyntax expression, ITypeSymbol expected, SemanticModel model) =>
        SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(expression).Type, expected);

    static bool IsLiteral(ExpressionSyntax expression) => expression.IsKind(SyntaxKind.NumericLiteralExpression) || IsNegatedLiteral(expression);

    static bool IsNegatedLiteral(ExpressionSyntax expression) =>
        expression is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand.RawKind: (int)SyntaxKind.NumericLiteralExpression };

    /// <summary>Asks the reference binder if the CLR number can be recovered without its legacy lowering rounding it.</summary>
    /// <param name="value">The exact C# number.</param>
    /// <param name="type">The C# scalar type.</param>
    /// <returns>Whether both the command value and event expectation bind unchanged.</returns>
    static bool BindsUnchanged(decimal value, SpecialType type)
    {
        const string Key = "fixture";
        var literal = value.ToString(CultureInfo.InvariantCulture);
        var scalar = type == SpecialType.System_Int64 ? "Int" : "Decimal";
        var source = string.Join(
            '\n',
            "module Probe",
            "  feature Fixtures",
            "    slice StateChange UseValue",
            "      command Use",
            $"        value {scalar}",
            "        produces Recorded",
            "          value = value",
            "      event Recorded",
            $"        value {scalar}",
            "      specification Example",
            "        when Use",
            $"          value = {literal}",
            "        then Recorded",
            $"          value = {literal}");
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("NumericFixture"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(Key), Key, "fixture.play", source);
        var result = new SemanticModelCompiler().Compile("NumericFixture", SemanticDocumentSet.Create([document], catalog));
        if (!result.Success)
        {
            return false;
        }

        var specification = result.Value!.Model.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        return Matches(specification.When!.Values.Single().Value, value) && Matches(specification.ThenEvents.Single().Values.Single().Value, value);
    }

    static bool Matches(SemanticValue bound, decimal value) => bound is SemanticNumberValue number && number.Value == value;

    bool Admits(decimal value, SpecialType type)
    {
        var key = (value, type);
        if (!_admitted.TryGetValue(key, out var admitted))
        {
            admitted = BindsUnchanged(value, type);
            _admitted.Add(key, admitted);
        }

        return admitted;
    }

    ExpressionSyntax? LiteralOrInitializer(ExpressionSyntax expression)
    {
        if (expression is not IdentifierNameSyntax || model.GetSymbolInfo(expression).Symbol is not IFieldSymbol { IsStatic: true } field)
        {
            return expression;
        }

        var initializer = RenderedFieldInitializer.Read(field, fixture, model.Compilation);
        return initializer is not null && initializer.SyntaxTree == expression.SyntaxTree ? MappingSourceReader.Unwrap(initializer) : null;
    }
}
