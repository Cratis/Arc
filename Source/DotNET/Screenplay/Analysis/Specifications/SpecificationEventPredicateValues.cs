// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads exact direct event-property values from an appended-event predicate.
/// </summary>
static class SpecificationEventPredicateValues
{
    const string PredicateParameter = "predicate";
    static readonly MappingSourceReader _sources = new(new());

    /// <summary>
    /// Reads every exact event value stated by an optional predicate.
    /// </summary>
    /// <param name="invocation">The appended-event assertion.</param>
    /// <param name="method">The exactly bound assertion method.</param>
    /// <param name="eventType">The event type the assertion names.</param>
    /// <param name="semanticModel">The semantic model owning the assertion.</param>
    /// <param name="draft">The scenario collecting exact value evidence.</param>
    /// <param name="values">The values in authored predicate order.</param>
    /// <param name="reason">The blocking reason when the predicate is not exact.</param>
    /// <param name="models">The models of every analyzed project, or null for a single-compilation reading.</param>
    /// <returns><see langword="true"/> when the predicate is absent or every value is exact.</returns>
    public static bool TryRead(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        ITypeSymbol eventType,
        SemanticModel semanticModel,
        SpecificationDraft draft,
        out IReadOnlyList<PropertyMappingModel> values,
        out string? reason,
        SemanticModels? models = null)
    {
        values = [];
        reason = null;
        var predicateParameters = DotNetInvocations.DefinitionOf(method).Parameters
            .Where(_ => string.Equals(_.Name, PredicateParameter, StringComparison.Ordinal))
            .ToArray();
        if (predicateParameters.Length == 0)
        {
            return true;
        }

        if (predicateParameters.Length != 1 ||
            DotNetInvocations.ArgumentForParameter(invocation, method, PredicateParameter, semanticModel)?.Expression is not LambdaExpressionSyntax predicate ||
            predicate.Body is not ExpressionSyntax body ||
            ParameterOf(predicate, semanticModel) is not { } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter.Type, eventType))
        {
            reason = "an expected event predicate is not an exact single-parameter expression";
            return false;
        }

        var recovered = new List<(PropertyMappingModel Value, Location Source)>();
        var properties = new HashSet<string>(StringComparer.Ordinal);
        var unstatable = new List<string>();
        if (!TryRead(body, eventType, parameter, semanticModel, draft, recovered, properties, unstatable, models))
        {
            reason = unstatable.Count > 0
                ? $"an expected event predicate states {unstatable[0]}"
                : "an expected event predicate is not a conjunction of direct event-property equalities to constants the document can state";
            return false;
        }

        foreach (var (value, source) in recovered)
        {
            draft.AddValue(value, source);
        }

        values = [.. recovered.Select(_ => _.Value)];
        return true;
    }

    static IParameterSymbol? ParameterOf(LambdaExpressionSyntax predicate, SemanticModel semanticModel) => predicate switch
    {
        SimpleLambdaExpressionSyntax simple => semanticModel.GetDeclaredSymbol(simple.Parameter),
        ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var parameter] } => semanticModel.GetDeclaredSymbol(parameter),
        _ => null
    };

    static bool TryRead(
        ExpressionSyntax expression,
        ITypeSymbol eventType,
        IParameterSymbol parameter,
        SemanticModel semanticModel,
        SpecificationDraft draft,
        List<(PropertyMappingModel Value, Location Source)> values,
        HashSet<string> properties,
        List<string> unstatable,
        SemanticModels? models)
    {
        expression = Unwrap(expression);
        if (SpecificationEventCollectionValues.Read(expression, eventType, parameter, semanticModel, out var collectionReason, models) is { } collection)
        {
            if (!properties.Add(collection.Property))
            {
                return false;
            }

            values.Add((collection, expression.GetLocation()));
            return true;
        }

        if (collectionReason is not null)
        {
            unstatable.Add(collectionReason);
            return false;
        }

        if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } conjunction)
        {
            return TryRead(conjunction.Left, eventType, parameter, semanticModel, draft, values, properties, unstatable, models) &&
                   TryRead(conjunction.Right, eventType, parameter, semanticModel, draft, values, properties, unstatable, models);
        }

        if (expression is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equality)
        {
            return false;
        }

        return TryRead(equality, equality.Left, equality.Right, eventType, parameter, semanticModel, draft, values, properties, unstatable, models) ||
               TryRead(equality, equality.Right, equality.Left, eventType, parameter, semanticModel, draft, values, properties, unstatable, models);
    }

    static bool TryRead(
        BinaryExpressionSyntax equality,
        ExpressionSyntax memberOperand,
        ExpressionSyntax valueOperand,
        ITypeSymbol eventType,
        IParameterSymbol parameter,
        SemanticModel semanticModel,
        SpecificationDraft draft,
        List<(PropertyMappingModel Value, Location Source)> values,
        HashSet<string> properties,
        List<string> unstatable,
        SemanticModels? models)
    {
        var memberExpression = Unwrap(memberOperand);
        var valueExpression = Unwrap(valueOperand);
        if (memberExpression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member ||
            !SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(receiver).Symbol, parameter) ||
            semanticModel.GetSymbolInfo(member).Symbol is not IPropertySymbol property ||
            !SymbolEqualityComparer.Default.Equals(property.ContainingType, eventType))
        {
            return false;
        }

        if (!ValuePreservingConversions.Preserves(valueExpression, semanticModel, models, trustFrameworkMetadata: true))
        {
            unstatable.Add($"'{eventType.Name}.{property.Name}' through a user-defined conversion that cannot be proven to forward its backing value unchanged");
            return false;
        }

        if (draft.CaseValues?.TryRead(valueExpression, semanticModel, property.Type, allowsNull: false, out var bound) == true)
        {
            if (bound is null || !properties.Add(property.Name))
            {
                return false;
            }

            values.Add((new(property.Name, bound), valueExpression.GetLocation()));
            return true;
        }

        var stated = HoistedFixtureValue.Of(valueExpression, property.Type, semanticModel);
        if (stated != valueExpression && !ValuePreservingConversions.Preserves(stated, semanticModel, models, trustFrameworkMetadata: true))
        {
            unstatable.Add($"'{eventType.Name}.{property.Name}' through a user-defined conversion that cannot be proven to forward its backing value unchanged");
            return false;
        }

        var constant = semanticModel.GetConstantValue(stated);
        if (!constant.HasValue && draft.RenderedCommand?.EnumInitializer(valueExpression, property.Type, semanticModel) is { } enumValue)
        {
            constant = semanticModel.GetConstantValue(enumValue);
        }

        if (!constant.HasValue)
        {
            var operand = stated == valueExpression ? valueOperand : stated;
            return UuidComparisonOperands.IsUuid(property.Type)
                ? TryReadUuid(equality, memberOperand, operand, valueExpression.GetLocation(), property, semanticModel, values, properties, unstatable, models)
                : TryReadExact(equality, memberOperand, operand, valueExpression.GetLocation(), property, semanticModel, values, properties, models);
        }

        if (!StatableValues.TryState(property.Type, constant.Value, out var value))
        {
            var semanticModels = models ?? new SemanticModels([semanticModel.Compilation]);
            var marked = new SpecificationMarkedValues(semanticModels);
            unstatable.Add(StatableValues.WhyNot(eventType, property, constant.Value, marked.Protects(property) || marked.States(valueOperand, semanticModel)));
            return false;
        }

        if (value is null)
        {
            unstatable.Add($"it states '{eventType.Name}.{property.Name}' as null, which the Screenplay binder does not accept in this fixture");
            return false;
        }

        if (!properties.Add(property.Name))
        {
            return false;
        }

        values.Add((new(property.Name, new LiteralSource(value)), valueExpression.GetLocation()));
        return true;
    }

    static bool TryReadExact(
        BinaryExpressionSyntax equality,
        ExpressionSyntax member,
        ExpressionSyntax value,
        Location source,
        IPropertySymbol property,
        SemanticModel model,
        List<(PropertyMappingModel Value, Location Source)> values,
        HashSet<string> properties,
        SemanticModels? models)
    {
        models ??= new SemanticModels([model.Compilation]);
        var type = HoistedFixtureValue.Required(property.Type);
        if (_sources.ReadQueryLiteral(Unwrap(value), model, type, type) is not { Value: not null } literal ||
            !ComparesExactly(equality, member, type, model, models) ||
            !properties.Add(property.Name))
        {
            return false;
        }

        values.Add((new(property.Name, literal), source));
        return true;
    }

    /// <summary>
    /// Proves the comparison is the equality of the type itself, and not one the application wrote.
    /// </summary>
    /// <param name="equality">The bound comparison.</param>
    /// <param name="member">The event-property operand.</param>
    /// <param name="type">The type of a present value.</param>
    /// <param name="model">The model binding the comparison.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>True when the comparison compares the values.</returns>
    static bool ComparesExactly(BinaryExpressionSyntax equality, ExpressionSyntax member, ITypeSymbol type, SemanticModel model, SemanticModels models) =>
        model.GetOperation(equality) is IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals, OperatorMethod: { Parameters: [var left, var right] } method } &&
        SymbolEqualityComparer.Default.Equals(method.ContainingType, type) &&
        SymbolEqualityComparer.Default.Equals(left.Type, type) &&
        SymbolEqualityComparer.Default.Equals(right.Type, type) &&
        ValuePreservingConversions.Preserves(member, model, models, trustFrameworkMetadata: true) &&
        type is INamedTypeSymbol named && !SpecificationUuidEquality.HasAuthoredEquality(named, models);

    static bool TryReadUuid(
        BinaryExpressionSyntax equality,
        ExpressionSyntax member,
        ExpressionSyntax value,
        Location source,
        IPropertySymbol property,
        SemanticModel model,
        List<(PropertyMappingModel Value, Location Source)> values,
        HashSet<string> properties,
        List<string> unstatable,
        SemanticModels? models)
    {
        models ??= new SemanticModels([model.Compilation]);
        var (uuid, isProtected) = SpecificationUuidValues.Read(value, property, model, models);
        if (uuid is null)
        {
            return false;
        }

        if (SpecificationMarkedValues.RefusesUuid(isProtected, models))
        {
            unstatable.Add($"'{property.ContainingType.Name}.{property.Name}' with a UUID that is marked as personal or secret data");
            return false;
        }

        if (!SpecificationUuidEquality.ComparesUuid(equality, member, value, property, model, models))
        {
            unstatable.Add($"'{property.ContainingType.Name}.{property.Name}' in a comparison that cannot be proven to compare the UUID itself");
            return false;
        }

        if (!properties.Add(property.Name))
        {
            return false;
        }

        values.Add((new(property.Name, new LiteralSource(uuid)), source));
        return true;
    }

    static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }
}
