// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis;

/// <summary>
/// Proves that conversions preserve a concept's backing value.
/// </summary>
internal static class ValuePreservingConversions
{
    /// <summary>
    /// Checks contextual conversions and explicit wrappers before an expression is unwrapped.
    /// </summary>
    /// <param name="expression">The expression as authored.</param>
    /// <param name="model">The expression's semantic model.</param>
    /// <param name="models">The models of every analyzed project, or null for a single-compilation reading.</param>
    /// <param name="trustFrameworkMetadata">Whether fixture reading may trust a metadata-only framework backing conversion.</param>
    /// <returns>Whether every applied user-defined conversion forwards unchanged.</returns>
    internal static bool Preserves(ExpressionSyntax expression, SemanticModel model, SemanticModels? models = null, bool trustFrameworkMetadata = false)
    {
        models ??= new([model.Compilation]);
        return Unproven(expression, model, method => Forwards(method, models, trustFrameworkMetadata)) is null;
    }

    /// <summary>
    /// Finds a conversion that prevents an event source from being stated faithfully.
    /// </summary>
    /// <param name="expression">The source expression as authored.</param>
    /// <param name="model">The expression's semantic model.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>The unproven operator, or null when the conversions preserve the value.</returns>
    internal static IMethodSymbol? UnprovenEventSourceConversion(ExpressionSyntax expression, SemanticModel model, SemanticModels models) =>
        Unproven(expression, model, method => !method.ReturnType.Is(WellKnownTypeNames.EventSourceId) || ForwardsEventSource(method, models));

    static IMethodSymbol? Unproven(ExpressionSyntax expression, SemanticModel model, Func<IMethodSymbol, bool> forwards)
    {
        if (model.GetConversion(expression).MethodSymbol is { } method && !forwards(method))
        {
            return method;
        }

        return UnprovenOperation(model.GetOperation(expression), forwards) ?? UnprovenWrapper(expression, model, forwards);
    }

    static IMethodSymbol? UnprovenWrapper(ExpressionSyntax expression, SemanticModel model, Func<IMethodSymbol, bool> forwards) => expression switch
    {
        ParenthesizedExpressionSyntax parentheses => Unproven(parentheses.Expression, model, forwards),
        CastExpressionSyntax cast => Unproven(cast.Expression, model, forwards),
        PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppress => Unproven(suppress.Operand, model, forwards),
        _ => null
    };

    static IMethodSymbol? UnprovenOperation(IOperation? operation, Func<IMethodSymbol, bool> forwards) => operation switch
    {
        IConversionOperation { OperatorMethod: { } method } when !forwards(method) => method,
        IConversionOperation conversion => UnprovenOperation(conversion.Operand, forwards),
        IParenthesizedOperation parentheses => UnprovenOperation(parentheses.Operand, forwards),
        _ => null
    };

    static bool ForwardsEventSource(IMethodSymbol method, SemanticModels models)
    {
        if (method.DeclaringSyntaxReferences.Length == 0)
        {
            method = models.SourceOf(method) ?? method;
            if (method.DeclaringSyntaxReferences.Length == 0 && method.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return method.Parameters is [var parameter] &&
            method.DeclaringSyntaxReferences.Select(reference => ReturnedExpression(reference.GetSyntax())).OfType<ExpressionSyntax>()
                .Any(expression => models.For(expression.SyntaxTree)?.GetOperation(expression) is IObjectCreationOperation
                    { Type: { } type, Initializer: null, Arguments: [var argument] } && type.Is(WellKnownTypeNames.EventSourceId) &&
                    IsEventSourceArgument(argument.Value, parameter));
    }

    static bool IsEventSourceArgument(IOperation operation, IParameterSymbol parameter) => operation switch
    {
        IParameterReferenceOperation => IsParameterReference(operation, parameter),
        IConversionOperation { OperatorMethod: { } method } conversion when IsFrameworkValueExtraction(method) =>
            IsParameterReference(conversion.Operand, parameter),
        IInvocationOperation { TargetMethod: { IsStatic: false, Parameters: [] } target, Instance: { } value } when string.Equals(target.Name, "ToString", StringComparison.Ordinal) =>
            IsParameterValue(value, parameter),
        _ => IsParameterValue(operation, parameter)
    };

    static bool IsParameterReference(IOperation operation, IParameterSymbol parameter) => operation switch
    {
        IParameterReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter),
        IConversionOperation { IsImplicit: true, Conversion.IsReference: true, Operand: var operand } => IsParameterReference(operand, parameter),
        _ => false
    };

    static bool IsParameterValue(IOperation operation, IParameterSymbol parameter) =>
        operation is IPropertyReferenceOperation { Property: var property, Instance: { } instance } &&
        string.Equals(property.Name, "Value", StringComparison.Ordinal) && property.ContainingType.Is(WellKnownTypeNames.ConceptAs) &&
        property.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal) && IsParameterReference(instance, parameter);

    static bool Forwards(IMethodSymbol? method, SemanticModels models, bool trustFrameworkMetadata)
    {
        if (IsFrameworkValueExtraction(method))
        {
            return true;
        }
        if (!HasBackingParameter(method))
        {
            return false;
        }

        method = models.SourceOf(method!) ?? method!;
        if (trustFrameworkMetadata && method.DeclaringSyntaxReferences.Length == 0 && method.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal))
        {
            return true;
        }

        return method.DeclaringSyntaxReferences.Select(reference => ReturnedExpression(reference.GetSyntax()))
            .OfType<ExpressionSyntax>().Any(expression => ConstructsUnchanged(expression, method.Parameters[0], method.ReturnType, models));
    }

    static bool HasBackingParameter(IMethodSymbol? method) =>
        method is { Parameters: [var parameter] } &&
        method.ReturnType.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [var backing] } &&
        SymbolEqualityComparer.Default.Equals(parameter.Type, backing);

    /// <summary>
    /// Recognizes the framework base's unchanged Value extraction, the same trusted boundary as constructor forwarding.
    /// </summary>
    /// <param name="method">The applied conversion.</param>
    /// <returns>Whether this is the framework's backing-value conversion.</returns>
    static bool IsFrameworkValueExtraction(IMethodSymbol? method) =>
        method is { Parameters: [var parameter], ContainingType: { TypeArguments: [var backing] } type } &&
        string.Equals(method.Name, "op_Implicit", StringComparison.Ordinal) && type.Is(WellKnownTypeNames.ConceptAs) && type.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal) &&
        SymbolEqualityComparer.Default.Equals(parameter.Type, type) && SymbolEqualityComparer.Default.Equals(method.ReturnType, backing);

    static ExpressionSyntax? ReturnedExpression(SyntaxNode declaration) => declaration switch
    {
        ConversionOperatorDeclarationSyntax { ExpressionBody.Expression: var expression } => expression,
        ConversionOperatorDeclarationSyntax { Body.Statements: [ReturnStatementSyntax { Expression: var expression }] } => expression,
        _ => null
    };

    static bool ConstructsUnchanged(ExpressionSyntax expression, IParameterSymbol parameter, ITypeSymbol target, SemanticModels models)
    {
        if (models.For(expression.SyntaxTree) is not { } model)
        {
            return false;
        }
        if (model.GetOperation(expression) is not IObjectCreationOperation { Constructor: { } constructor, Initializer: null, Arguments: [var argument] } creation)
        {
            return false;
        }
        if (!SymbolEqualityComparer.Default.Equals(creation.Type, target) || !IsUnchangedArgument(argument, parameter))
        {
            return false;
        }

        return new UuidConstructorForwarding(models).Read(constructor, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default));
    }

    static bool IsUnchangedArgument(IArgumentOperation argument, IParameterSymbol parameter) =>
        argument.InConversion.IsIdentity && argument.Value is IParameterReferenceOperation reference &&
        SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter);
}
