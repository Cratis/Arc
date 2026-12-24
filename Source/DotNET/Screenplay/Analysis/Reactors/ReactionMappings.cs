// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Reactors;

/// <summary>
/// Reads the values a reactor handler gives an event or command it constructs.
/// </summary>
/// <remarks>
/// A reaction maps values from its triggering event, the time it occurred and constants - nothing else. A construction
/// is only stated when every property it sets is one of those and every property that can be set is set, because a
/// property left at its default is a value the reaction would not state, and a value worked out by code is one it
/// cannot.
/// </remarks>
public static class ReactionMappings
{
    /// <summary>
    /// The largest whole number a document's number holds exactly, since numbers are written as doubles.
    /// </summary>
    const long ExactDoubleLimit = 9_007_199_254_740_992;

    /// <summary>
    /// The magnitude below which a decimal is converted to a double and back without overflow.
    /// </summary>
    const decimal ExactDecimalLimit = 1_000_000_000_000_000m;

    /// <summary>
    /// Reads every mapping of a construction.
    /// </summary>
    /// <param name="creation">The construction to read.</param>
    /// <param name="semanticModel">The model the construction is read through.</param>
    /// <param name="target">The type being constructed.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <param name="context">The parameter carrying the event context, if the handler takes it.</param>
    /// <param name="refusal">The classified refusal parameter within a branch, if any.</param>
    /// <param name="constraint">Whether the branch selects constraint refusals.</param>
    /// <returns>The mappings in the order the type declares its properties, or <see langword="null"/> when any value is code.</returns>
    /// <remarks>
    /// Every property the type carries has to be given a value, and given it directly: a positional record property
    /// through its constructor argument, or an automatic property without an initializer through the object
    /// initializer. A computed property, one with an initializer or an accessor body, or a type deriving from another
    /// carries a value the construction does not state, so the construction stays code.
    /// </remarks>
    public static IReadOnlyList<PropertyMappingModel>? Read(
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel semanticModel,
        INamedTypeSymbol target,
        IParameterSymbol trigger,
        IParameterSymbol? context,
        IParameterSymbol? refusal = null,
        bool constraint = false)
    {
        if (!IsPlain(target) || semanticModel.GetSymbolInfo(creation).Symbol is not IMethodSymbol constructor)
        {
            return null;
        }

        var properties = target.DeclaredProperties().ToList();
        var mapped = new Dictionary<string, PropertyMappingModel>(StringComparer.Ordinal);
        var arguments = creation.ArgumentList?.Arguments ?? default;

        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var name = argument.NameColon?.Name.Identifier.ValueText ??
                (index < constructor.Parameters.Length ? constructor.Parameters[index].Name : null);
            var property = properties.Find(_ => string.Equals(_.Name, name, StringComparison.Ordinal));
            if (property is null || !IsPositional(property) || !Add(mapped, property, argument.Expression, semanticModel, trigger, context, refusal, constraint))
            {
                return null;
            }
        }

        foreach (var initialized in creation.Initializer?.Expressions ?? [])
        {
            if (initialized is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax } assignment ||
                semanticModel.GetSymbolInfo(assignment.Left).Symbol is not IPropertySymbol assigned ||
                properties.Find(_ => string.Equals(_.Name, assigned.Name, StringComparison.Ordinal)) is not { } property ||
                !IsAutomatic(property) ||
                !Add(mapped, property, assignment.Right, semanticModel, trigger, context, refusal, constraint))
            {
                return null;
            }
        }

        return properties.TrueForAll(_ => mapped.ContainsKey(_.Name)) ? [.. properties.Select(_ => mapped[_.Name])] : null;
    }

    /// <summary>
    /// Reads an explicit destination from the same values supported by payload mappings.
    /// </summary>
    /// <param name="expression">The destination expression.</param>
    /// <param name="model">The semantic model resolving the value.</param>
    /// <param name="handler">The handler supplying the trigger and context.</param>
    /// <returns>The exact source, or null when it is code.</returns>
    internal static MappingSourceModel? Destination(ExpressionSyntax expression, SemanticModel model, IMethodSymbol handler)
    {
        var type = model.GetTypeInfo(expression).Type;
        if (type is null)
        {
            return null;
        }
        if (!RequiredScalar(type))
        {
            return null;
        }
        var source = SourceOf(expression, model, type, handler.Parameters[0], handler.Parameters.Length > 1 ? handler.Parameters[1] : null);

        return SupportedDestination(source);
    }

    /// <summary>
    /// Determines whether a destination is the event source identifier of the event being handled.
    /// </summary>
    /// <param name="expression">The destination expression.</param>
    /// <param name="model">The semantic model resolving the value.</param>
    /// <param name="handler">The handler supplying the context.</param>
    /// <returns>True for <c>context.EventSourceId</c> of the handler's own context parameter.</returns>
    internal static bool IsTriggerEventSource(ExpressionSyntax expression, SemanticModel model, IMethodSymbol handler) =>
        handler.Parameters.Length > 1 &&
        expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member &&
        string.Equals(member.Name.Identifier.ValueText, "EventSourceId", StringComparison.Ordinal) &&
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, handler.Parameters[1]) &&
        model.GetSymbolInfo(member).Symbol is IPropertySymbol { IsStatic: false, IsIndexer: false };

    /// <summary>
    /// Determines whether constructing a type does nothing but put the values it is given into its properties.
    /// </summary>
    /// <param name="type">The type being constructed.</param>
    /// <returns>True when it derives from nothing but <see langword="object"/> and declares no field of its own.</returns>
    /// <remarks>
    /// A base type receives its values through an initializer that may change them, and a field may be initialized by
    /// code that runs on construction, so either keeps the construction code.
    /// </remarks>
    internal static bool IsPlain(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class &&
        type.BaseType?.SpecialType == SpecialType.System_Object &&
        !type.GetMembers().OfType<IFieldSymbol>().Any(_ => !_.IsStatic && !_.IsImplicitlyDeclared);

    /// <summary>
    /// Determines whether a property is the one the compiler synthesizes for a positional record parameter.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns>True when its value is exactly the argument given for the parameter.</returns>
    /// <remarks>
    /// A positional parameter can also be declared again as a property of its own, initialized from the parameter by
    /// code - <c>public string Name { get; init; } = Name.Trim();</c> - in which case the value it carries is not the
    /// argument. Only the synthesized property is a pass-through.
    /// </remarks>
    internal static bool IsPositional(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.Length > 0 &&
        property.DeclaringSyntaxReferences.All(_ => _.GetSyntax() is ParameterSyntax);

    /// <summary>
    /// Determines whether a property is an automatic property that can be set and has no initializer.
    /// </summary>
    /// <remarks>
    /// A partial property is not automatic: its defining declaration has no accessor bodies, but the implementing one can change the value.
    /// The modifier is read from source, as a symbol seen through another project's references does not tell that it is partial.
    /// </remarks>
    /// <param name="property">The property.</param>
    /// <returns>True when assigning it stores exactly the value assigned.</returns>
    internal static bool IsAutomatic(IPropertySymbol property) =>
        property.SetMethod is not null &&
        !IsPartial(property) &&
        property.DeclaringSyntaxReferences.Length > 0 &&
        property.DeclaringSyntaxReferences.All(_ => _.GetSyntax() is PropertyDeclarationSyntax
        {
            Initializer: null,
            ExpressionBody: null,
            AccessorList: { } accessors
        } && accessors.Accessors.All(accessor => accessor is { Body: null, ExpressionBody: null }));

    /// <summary>
    /// Determines whether a property is declared as partial.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns>True when another declaration implements it.</returns>
    internal static bool IsPartial(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.Any(_ => _.GetSyntax() is PropertyDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));

    static bool RequiredScalar(ITypeSymbol type) => type.NullableAnnotation != NullableAnnotation.Annotated && Types.CollectionElements.ElementOf(type) is null;

    static MappingSourceModel? SupportedDestination(MappingSourceModel? source) => source switch
    {
        PropertyPathSource => source,
        LiteralSource { Value: string text } when !string.IsNullOrWhiteSpace(text) => source,
        _ => null
    };

    /// <summary>
    /// Adds the mapping of one property.
    /// </summary>
    /// <param name="mapped">The mappings read so far.</param>
    /// <param name="property">The property set.</param>
    /// <param name="expression">The expression setting it.</param>
    /// <param name="semanticModel">The model the expression is read through.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <param name="context">The parameter carrying the event context.</param>
    /// <param name="refusal">The branch refusal parameter.</param>
    /// <param name="constraint">Whether the selector admits constraint values.</param>
    /// <returns>True when the value could be stated.</returns>
    static bool Add(
        Dictionary<string, PropertyMappingModel> mapped,
        IPropertySymbol property,
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        IParameterSymbol trigger,
        IParameterSymbol? context,
        IParameterSymbol? refusal,
        bool constraint)
    {
        var (value, type) = ImmutablePayloadOf(expression, semanticModel, property.Type) ?? (expression, property.Type);
        if (mapped.ContainsKey(property.Name) || SourceOf(value, semanticModel, type, trigger, context, refusal, constraint) is not { } source)
        {
            return false;
        }

        mapped[property.Name] = new(property.Name, source);

        return true;
    }

    static (ExpressionSyntax Value, ITypeSymbol Type)? ImmutablePayloadOf(ExpressionSyntax expression, SemanticModel model, ITypeSymbol target)
    {
        if (expression is not InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax,
                ArgumentList.Arguments: [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var value }]
            } ||
            ImmutableArrayElement(expression, model) is not { } element)
        {
            return null;
        }

        // The portable mapping keeps the elements, not the concrete CLR collection type.
        return model.GetTypeInfo(value).Type is { } sourceType &&
            HasCollectionElement(sourceType, element) && HasCollectionElement(target, element) && PreservesCollection(expression, value, model)
            ? (value, sourceType) : null;
    }

    static ITypeSymbol? ImmutableArrayElement(ExpressionSyntax expression, SemanticModel model) =>
        model.GetSymbolInfo(expression).Symbol is IMethodSymbol
        {
            IsStatic: true,
            ReducedFrom: null,
            TypeArguments: [var element]
        } method && string.Equals(method.Name, "ToImmutableArray", StringComparison.Ordinal) &&
            string.Equals(method.ContainingAssembly.Name, "System.Collections.Immutable", StringComparison.Ordinal) &&
            method.ContainingType.Is("System.Collections.Immutable.ImmutableArray") ? element : null;

    static bool HasCollectionElement(ITypeSymbol type, ITypeSymbol element) =>
        SymbolEqualityComparer.Default.Equals(Types.CollectionElements.ElementOf(type), element);

    static bool PreservesCollection(ExpressionSyntax collection, ExpressionSyntax value, SemanticModel model) =>
        !model.GetConversion(collection).IsUserDefined && !model.GetConversion(value).IsUserDefined;

    /// <summary>
    /// Reads where one value comes from.
    /// </summary>
    /// <param name="expression">The expression giving the value.</param>
    /// <param name="semanticModel">The model the expression is read through.</param>
    /// <param name="target">The type of the property the value is given to.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <param name="context">The parameter carrying the event context.</param>
    /// <param name="refusal">The branch refusal parameter.</param>
    /// <param name="constraint">Whether the selector admits constraint values.</param>
    /// <returns>The source, or <see langword="null"/> when the value is code.</returns>
    static MappingSourceModel? SourceOf(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        ITypeSymbol target,
        IParameterSymbol trigger,
        IParameterSymbol? context,
        IParameterSymbol? refusal = null,
        bool constraint = false)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        if (refusal is not null && RefusalMappings.Read(expression, semanticModel, target, refusal, constraint) is { } refusalSource)
        {
            return refusalSource;
        }

        var constant = semanticModel.GetConstantValue(expression);
        if (constant.HasValue)
        {
            return ConstantOf(expression, semanticModel, constant.Value);
        }

        if (expression is IdentifierNameSyntax alias &&
            semanticModel.GetSymbolInfo(alias).Symbol is ILocalSymbol local &&
            ReactionLocalAliases.Read(local, semanticModel, trigger) is { } aliased &&
            SymbolEqualityComparer.Default.Equals(local.Type, target) &&
            trigger.Type.DeclaredProperties().Any(_ => string.Equals(_.Name, aliased.Name, StringComparison.Ordinal)))
        {
            return new PropertyPathSource(aliased.Name);
        }

        if (expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member ||
            semanticModel.GetSymbolInfo(member).Symbol is not IPropertySymbol { IsStatic: false } property ||
            !SymbolEqualityComparer.Default.Equals(semanticModel.GetTypeInfo(member).Type, target))
        {
            return null;
        }

        var owner = semanticModel.GetSymbolInfo(receiver).Symbol;
        if (SymbolEqualityComparer.Default.Equals(owner, trigger) &&
            trigger.Type.DeclaredProperties().Any(_ => string.Equals(_.Name, property.Name, StringComparison.Ordinal)))
        {
            return new PropertyPathSource(property.Name);
        }

        return context is not null && SymbolEqualityComparer.Default.Equals(owner, context) &&
            string.Equals(property.Name, ReactionReader.OccurredProperty, StringComparison.Ordinal)
                ? new ContextSource(ReactionReader.OccurredContext)
                : null;
    }

    /// <summary>
    /// Reads a constant the document can state.
    /// </summary>
    /// <param name="expression">The expression the constant was read from.</param>
    /// <param name="semanticModel">The model the expression is read through.</param>
    /// <param name="value">The value of the constant.</param>
    /// <returns>The source, or <see langword="null"/> when the constant has no form in the document.</returns>
    static LiteralSource? ConstantOf(ExpressionSyntax expression, SemanticModel semanticModel, object? value)
    {
        if (EnumConstants.EnumerationOf(expression, semanticModel) is { } enumeration)
        {
            return EnumConstants.TryResolve(enumeration, value, out var member) ? new(member) : null;
        }

        return value switch
        {
            string or bool or int => new(value),
            long number when number is >= -ExactDoubleLimit and <= ExactDoubleLimit => new(value),
            double number when double.IsFinite(number) => new(value),
            decimal number when number is > -ExactDecimalLimit and < ExactDecimalLimit && DoubleToDecimal.Convert((double)number) == number => new(value),
            _ => null
        };
    }
}
