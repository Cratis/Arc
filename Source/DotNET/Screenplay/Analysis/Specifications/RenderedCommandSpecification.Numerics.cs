// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

internal sealed partial class RenderedCommandSpecification
{
    /// <summary>Checks that a handler expression reads the command's synthesized positional property.</summary>
    /// <param name="expression">The expression under proof.</param>
    /// <param name="command">The positional command.</param>
    /// <param name="model">The model binding the handler.</param>
    /// <returns>Whether the expression reads a positional property.</returns>
    internal static bool IsCommandParameterProperty(ExpressionSyntax expression, INamedTypeSymbol command, SemanticModel model)
    {
        if (expression is not IdentifierNameSyntax || model.GetSymbolInfo(expression).Symbol is not IPropertySymbol property)
        {
            return false;
        }

        return SymbolEqualityComparer.Default.Equals(property.ContainingType, command) &&
            property.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).ToList() is [ParameterSyntax];
    }

    static RenderedCommandSpecification? DescribeNumeric(string name, List<InvocationExpressionSyntax> calls, Fixture fixture)
    {
        var (scenario, command, model) = fixture;
        if (calls.Where(call => IsTrue(Predicate(call, model))).ToList() is not [var exists] ||
            SameAssertion(exists, exists, fixture) is not INamedTypeSymbol eventType)
        {
            return null;
        }

        if (!ReturnsOneEvent(command, eventType, model.Compilation))
        {
            return null;
        }

        var comparisons = calls.Where(call => call != exists).ToList();
        var reader = new RenderedNumericValues(scenario.ContainingType, model);
        var values = ReadNumericAssertions(comparisons, (exists, fixture), eventType, reader);
        return values is null ? null : new(name, [exists, .. comparisons.Skip(1)], command, scenario.ContainingType, new(reader, values));
    }

    static List<(PropertyMappingModel Value, Location Source)>? ReadNumericAssertions(
        List<InvocationExpressionSyntax> comparisons,
        (InvocationExpressionSyntax Exists, Fixture Fixture) occurrence,
        INamedTypeSymbol eventType,
        RenderedNumericValues reader)
    {
        if (comparisons.Count == 0)
        {
            return null;
        }

        var remaining = eventType.DeclaredProperties().ToHashSet(SymbolEqualityComparer.Default);
        var values = new List<(PropertyMappingModel Value, Location Source)>();
        foreach (var call in comparisons)
        {
            if (ReadComparison(call, occurrence, reader) is not { } comparison || !remaining.Remove(comparison.Property))
            {
                return null;
            }

            values.Add((new(comparison.Property.Name, comparison.Number), comparison.Location));
        }

        return remaining.Count == 0 ? values : null;
    }

    static (IPropertySymbol Property, RenderedNumericLiteral Number, Location Location)? ReadComparison(
        InvocationExpressionSyntax call, (InvocationExpressionSyntax Exists, Fixture Fixture) occurrence, RenderedNumericValues reader)
    {
        var model = occurrence.Fixture.Model;
        if (SameAssertion(occurrence.Exists, call, occurrence.Fixture) is null ||
            Predicate(call, model) is not SimpleLambdaExpressionSyntax { Body: BinaryExpressionSyntax equality } predicate)
        {
            return null;
        }

        if (EqualityProperty(equality, predicate.Parameter, model) is not { } property || reader.Read(equality.Right, property.Type) is not { } number)
        {
            return null;
        }

        return (property, number, equality.Right.GetLocation());
    }

    static IPropertySymbol? EqualityProperty(BinaryExpressionSyntax equality, ParameterSyntax parameter, SemanticModel model)
    {
        if (!equality.IsKind(SyntaxKind.EqualsExpression) ||
            equality.Left is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member)
        {
            return null;
        }

        return SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, model.GetDeclaredSymbol(parameter))
            ? model.GetSymbolInfo(member).Symbol as IPropertySymbol
            : null;
    }

    /// <summary>Proves a unique possible witness for an assertion helper that matches any append.</summary>
    /// <param name="command">The executed command.</param>
    /// <param name="eventType">The asserted event.</param>
    /// <param name="compilation">The model containing both artifacts.</param>
    /// <returns>Whether the handler constructs a single, side-effect-free event.</returns>
    static bool ReturnsOneEvent(INamedTypeSymbol command, INamedTypeSymbol eventType, Compilation compilation)
    {
        if (command.GetMembers(CommandReader.HandleMethod) is not [IMethodSymbol { IsStatic: false, Parameters.Length: 0 } handler] ||
            !SymbolEqualityComparer.Default.Equals(handler.ReturnType, eventType))
        {
            return false;
        }

        if (HandlerBodies.Of(handler).ToList() is not [BaseObjectCreationExpressionSyntax { ArgumentList: { } arguments, Initializer: null } creation] ||
            !compilation.SyntaxTrees.Contains(creation.SyntaxTree))
        {
            return false;
        }

        if (eventType.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).ToList() is not
                [RecordDeclarationSyntax { ParameterList: { } parameters, BaseList: null, Members.Count: 0 }])
        {
            return false;
        }

        var model = compilation.GetSemanticModel(creation.SyntaxTree);
        return arguments.Arguments.Count == parameters.Parameters.Count &&
            arguments.Arguments.All(argument => IsReturnedValue(argument.Expression, command, model));
    }

    static bool IsReturnedValue(ExpressionSyntax expression, INamedTypeSymbol command, SemanticModel model)
    {
        var valueType = model.GetTypeInfo(expression).Type;
        if (valueType is null || !RenderedNumericValues.Supports(valueType))
        {
            return false;
        }

        return RenderedNumericValues.DirectNumber(expression, valueType, model) is not null || IsCommandParameterProperty(expression, command, model);
    }
}
