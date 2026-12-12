// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Captures;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Cratis.Arc.Screenplay.Analysis.Specifications.RenderedPublicationSpecification;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Reads the typed values occupying the holes in the publication scenario template.</summary>
/// <param name="fixture">The scenario class owning any fixture fields.</param>
/// <param name="model">The model of the scenario syntax.</param>
/// <param name="models">Source semantic models.</param>
/// <param name="diagnostics">The diagnostic sink.</param>
internal sealed class RenderedPublicationSpecificationValues(INamedTypeSymbol fixture, SemanticModel model, SemanticModels models, ScreenplayDiagnostics diagnostics)
{
    readonly MappingSourceReader _literals = new(diagnostics);

    /// <summary>Reads positional source payload values.</summary>
    /// <param name="creation">The delivered event construction.</param>
    /// <param name="source">The delivered event type.</param>
    /// <returns>The literal payload assignments, or null if not recovered.</returns>
    internal List<RenderedPublicationValue>? Inputs(ObjectCreationExpressionSyntax creation, INamedTypeSymbol source)
    {
        if (PropertiesOf(source) is not { } properties || PrimaryConstructorOf(creation, source) is not { } constructor ||
            creation.ArgumentList is not { } arguments || arguments.Arguments.Count != properties.Count)
        {
            return null;
        }

        return ReadAll(properties, (property, index) => ValueOf(arguments.Arguments[index].Expression, constructor.Parameters[index].Type, property.Type, property.Name));
    }

    /// <summary>Reads the exact event-source identity supplied to the delivery.</summary>
    /// <param name="expression">The event-source expression.</param>
    /// <returns>The literal identity, or null if not recovered.</returns>
    internal RenderedPublicationValue? EventSource(ExpressionSyntax expression)
    {
        if (model.GetTypeInfo(expression).Type is not { } type ||
            model.GetConversion(expression) is not { IsImplicit: true, MethodSymbol: { } conversion } ||
            !IsIdentityConversion(type, conversion) ||
            ValueOf(expression, type, SourceType(type), null) is not { Literal.Value: string text } value)
        {
            return null;
        }

        return type.SpecialType == SpecialType.System_String || IsUuid(text) ? value : null;
    }

    /// <summary>Reads a value expectation for every target property in contract order.</summary>
    /// <param name="declaration">The scenario declaration.</param>
    /// <param name="target">The published event type.</param>
    /// <returns>The literal output assertions, or null if not recovered.</returns>
    internal List<RenderedPublicationValue>? Expectations(ClassDeclarationSyntax declaration, INamedTypeSymbol target)
    {
        if (PropertiesOf(target) is not { } properties)
        {
            return null;
        }

        var checks = declaration.Members.OfType<MethodDeclarationSyntax>()
            .Where(method => method.Identifier.ValueText.StartsWith("should_produce_event_1_with_", StringComparison.Ordinal)).ToList();
        return checks.Count == properties.Count
            ? ReadAll(properties, (property, index) => ExpectationOf(checks[index], property, target))
            : null;
    }

    /// <summary>Rebuilds the expected declarations of hoisted fixture values.</summary>
    /// <param name="values">The recognized values in first-use order.</param>
    /// <returns>The normalized declarations, or null if their uses differ from Stage.</returns>
    internal List<string>? Fixtures(IReadOnlyList<RenderedPublicationValue> values)
    {
        // Value registration is in first-use order: the event payload, its source identity, then the expectations.
        // Stage groups by declared type and rendered value, but only declares fixtures for repeated or complex values.
        var declarations = new List<string>();
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "_scenario", "_reactor", "_result", "_results", "_givenEventCount", "_facts", "_settled", "_principal", "_principalAccessor",
            "_readModels", "_readModelScenario", "_store", "_log", "_outbox", "_inbox", "_history", "_published", "_produced"
        };
        foreach (var group in values.GroupBy(value => (Type: Qualified(value.Type), value.Literal.Value)))
        {
            var first = group.First();
            var member = group.FirstOrDefault(value => value.Property is not null)?.Property ?? first.DefaultName;
            var stem = $"_{char.ToLowerInvariant(member[0])}{member[1..]}";
            var name = stem;
            for (var suffix = 2; !names.Add(name); suffix++)
            {
                name = $"{stem}{suffix}";
            }

            var hoisted = first.Complex || group.Count() > 1;
            if (group.Any(value => hoisted ? value.Field?.Name != name || value.Use != name : value.Field is not null))
            {
                return null;
            }

            if (hoisted)
            {
                declarations.Add($"static readonly {group.Key.Type} {name} = {first.Initializer};");
            }
        }

        return declarations;
    }

    static bool IsUuid(string text) => Guid.TryParseExact(text, "D", out var id) && text == id.ToString("D");

    static bool IsPrimary(IMethodSymbol constructor) => constructor.DeclaringSyntaxReferences.Any(reference =>
        reference.GetSyntax() is RecordDeclarationSyntax { ParameterList: not null });

    static bool IsIdentityConversion(ITypeSymbol type, IMethodSymbol conversion) =>
        conversion.ReturnType.Is(WellKnownTypeNames.EventSourceId) &&
        (type.SpecialType == SpecialType.System_String || type.Is("System.Guid")
            ? conversion.ContainingType.Is(WellKnownTypeNames.EventSourceId)
            : type is INamedTypeSymbol { BaseType: { TypeArguments: [var backing] } identity } &&
              identity.OriginalDefinition.Is(WellKnownTypeNames.EventSourceIdOfT) && backing.Is("System.Guid") &&
              SymbolEqualityComparer.Default.Equals(conversion.ContainingType, identity));

    static bool IsLiteralShape(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax literal => !literal.IsKind(SyntaxKind.DefaultLiteralExpression) &&
            !literal.IsKind(SyntaxKind.Utf8StringLiteralExpression),
        PrefixUnaryExpressionSyntax prefix => prefix.IsKind(SyntaxKind.UnaryMinusExpression) && prefix.Operand is LiteralExpressionSyntax,
        ObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ NameColon: null, Expression: var backing }], Initializer: null } => IsLiteralShape(backing),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Parse" }, ArgumentList.Arguments: [{ NameColon: null, Expression: LiteralExpressionSyntax }, ..] } invocation =>
            invocation.ArgumentList.Arguments.All(argument => argument.NameColon is null),
        MemberAccessExpressionSyntax => true,
        _ => false
    };

    static List<RenderedPublicationValue>? ReadAll(List<IPropertySymbol> properties, Func<IPropertySymbol, int, RenderedPublicationValue?> read)
    {
        var values = properties.Select(read).OfType<RenderedPublicationValue>().ToList();
        return values.Count == properties.Count ? values : null;
    }

    IMethodSymbol? PrimaryConstructorOf(ObjectCreationExpressionSyntax creation, INamedTypeSymbol source) =>
        model.GetSymbolInfo(creation).Symbol is IMethodSymbol constructor &&
        SymbolEqualityComparer.Default.Equals(source, constructor.ContainingType) &&
        models.SourceOf(constructor) is { } declaration && IsPrimary(declaration)
            ? constructor
            : null;

    RenderedPublicationValue? ExpectationOf(MethodDeclarationSyntax check, IPropertySymbol sourceProperty, INamedTypeSymbol target)
    {
        if (check.ExpressionBody?.Expression is not InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Expression: ParenthesizedExpressionSyntax
                    {
                        Expression: BinaryExpressionSyntax
                        {
                            Right: BinaryExpressionSyntax { Left: MemberAccessExpressionSyntax member, Right: var expected } equality
                        }
                    }
                }
            } ||
            !equality.IsKind(SyntaxKind.EqualsExpression) ||
            model.GetSymbolInfo(member).Symbol is not IPropertySymbol property ||
            property.Name != sourceProperty.Name ||
            !SymbolEqualityComparer.Default.Equals(property.ContainingType, target) ||
            (model.GetSymbolInfo(equality).Symbol is IMethodSymbol { IsImplicitlyDeclared: false, ContainingType.TypeKind: not TypeKind.Struct } &&
                property.Type.SpecialType != SpecialType.System_String))
        {
            return null;
        }

        return ValueOf(expected, property.Type, sourceProperty.Type, sourceProperty.Name);
    }

    RenderedPublicationValue? ValueOf(ExpressionSyntax use, ITypeSymbol type, ITypeSymbol sourceType, string? property)
    {
        if (!SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(use).Type, type))
        {
            return null;
        }

        var field = use is IdentifierNameSyntax ? model.GetSymbolInfo(use).Symbol as IFieldSymbol : null;
        var expression = field is null ? use : field.IsStatic ? RenderedFieldInitializer.Read(field, fixture, model.Compilation) : null;
        if (expression is null || !IsLiteralShape(expression) ||
            _literals.ReadQueryLiteral(expression, model, type, sourceType) is not { Value: not null } literal)
        {
            return null;
        }

        var backing = type.FindBase(WellKnownTypeNames.ConceptAs)?.TypeArguments[0] ?? type;
        var complex = backing.Is("System.Guid") || backing.Is("System.DateOnly") || backing.Is("System.DateTimeOffset");
        var name = backing.SpecialType == SpecialType.System_String && SymbolEqualityComparer.Default.Equals(backing, type) ? "Text" : type.Name;
        return new(property, type, literal, field, TokensOf(use), TokensOf(expression), name, complex);
    }

    List<IPropertySymbol>? PropertiesOf(INamedTypeSymbol type)
    {
        var source = models.SourceOf(type);
        var constructor = source.InstanceConstructors.FirstOrDefault(IsPrimary);
        var properties = constructor?.Parameters.Select(parameter => CaptureArguments.PropertyOf(parameter, source)).OfType<IPropertySymbol>().ToList();
        return properties is not null && constructor!.Parameters.Length == properties.Count ? properties : null;
    }

    ITypeSymbol SourceType(ITypeSymbol type) => type is INamedTypeSymbol named ? models.SourceOf(named) : type;

    string TokensOf(SyntaxNode node) => string.Join(' ', QualifiedTokens.Of(node, model));
}
