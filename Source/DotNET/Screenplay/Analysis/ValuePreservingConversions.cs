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
    enum EventSourceForwardingKind
    {
        Unproven = 0,
        Unchanged = 1,
        Text = 2
    }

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
    /// <returns>The unproven operator, if any, and whether an operator projects the parameter as text.</returns>
    internal static (IMethodSymbol? Unproven, bool ProjectsText) EventSourceConversions(ExpressionSyntax expression, SemanticModel model, SemanticModels models)
    {
        var projectsText = false;
        var unproven = Unproven(expression, model, method =>
        {
            var forwarding = EventSourceForwarding(method, models);
            projectsText |= forwarding == EventSourceForwardingKind.Text;
            return forwarding != EventSourceForwardingKind.Unproven;
        });
        return (unproven, projectsText);
    }

    /// <summary>
    /// Gets the expression a conversion declared in source returns.
    /// </summary>
    /// <param name="declaration">The declaration of the conversion.</param>
    /// <returns>The expression, or null when the conversion does more than return one.</returns>
    internal static ExpressionSyntax? ReturnedExpression(SyntaxNode declaration) => declaration switch
    {
        ConversionOperatorDeclarationSyntax { ExpressionBody.Expression: var expression } => expression,
        ConversionOperatorDeclarationSyntax { Body.Statements: [ReturnStatementSyntax { Expression: var expression }] } => expression,
        _ => null
    };

    static IMethodSymbol? Unproven(ExpressionSyntax expression, SemanticModel model, Func<IMethodSymbol, bool> forwards)
    {
        if (model.GetConversion(expression) is { IsUserDefined: true, MethodSymbol: { } method } && !forwards(method))
        {
            return method;
        }

        return UnprovenOperation(model.GetOperation(expression), forwards) ?? UnprovenWrapper(expression, model, forwards);
    }

    static IMethodSymbol? UnprovenWrapper(ExpressionSyntax expression, SemanticModel model, Func<IMethodSymbol, bool> forwards) => expression switch
    {
        ParenthesizedExpressionSyntax parentheses => Unproven(parentheses.Expression, model, forwards),
        CheckedExpressionSyntax overflow => Unproven(overflow.Expression, model, forwards),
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

    static EventSourceForwardingKind EventSourceForwarding(IMethodSymbol method, SemanticModels models)
    {
        // A referencing project can see its own copy of a method that still has syntax, so the authored one is always resolved.
        method = models.SourceOf(method) ?? method;
        if (method.DeclaringSyntaxReferences.Length == 0 && method.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal))
        {
            return EventSourceForwardingKind.Unchanged;
        }

        return method.Parameters is [var parameter] && method.DeclaringSyntaxReferences is [var reference] &&
            ReturnedExpression(reference.GetSyntax()) is { } expression
            ? EventSourceResult(expression, parameter, method.ReturnType, models)
            : EventSourceForwardingKind.Unproven;
    }

    static EventSourceForwardingKind EventSourceResult(ExpressionSyntax expression, IParameterSymbol parameter, ITypeSymbol target, SemanticModels models)
    {
        if (models.For(expression.SyntaxTree) is not { } model || model.GetOperation(expression) is not { } operation)
        {
            return EventSourceForwardingKind.Unproven;
        }

        var conversion = model.GetConversion(expression);
        if (IsFrameworkEventSourceConversion(conversion.MethodSymbol))
        {
            return UnchangedWhen(IsEventSourceArgument(operation, parameter));
        }

        if (operation is IObjectCreationOperation creation && SymbolEqualityComparer.Default.Equals(creation.Type, target))
        {
            return ConstructedEventSource(creation, conversion, parameter, models);
        }

        return UnchangedWhen(conversion.IsIdentity && ReturnsEventSourceArgument(operation, parameter));
    }

    static EventSourceForwardingKind UnchangedWhen(bool proven) =>
        proven ? EventSourceForwardingKind.Unchanged : EventSourceForwardingKind.Unproven;

    static bool IsFrameworkEventSourceConversion(IMethodSymbol? method) =>
        method is { DeclaringSyntaxReferences.Length: 0 } && method.ReturnType.Is(WellKnownTypeNames.EventSourceId) &&
        (method.ContainingType.Is(WellKnownTypeNames.EventSourceId) || method.ContainingType.Is(WellKnownTypeNames.EventSourceIdOfT)) &&
        method.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal);

    static bool ReturnsEventSourceArgument(IOperation operation, IParameterSymbol parameter) => operation switch
    {
        IConversionOperation { OperatorMethod: { } method, Operand: var operand } when IsFrameworkEventSourceConversion(method) =>
            IsEventSourceArgument(operand, parameter),
        _ => IsParameterReference(operation, parameter) || IsParameterValue(operation, parameter)
    };

    static EventSourceForwardingKind ConstructedEventSource(IObjectCreationOperation creation, Conversion conversion, IParameterSymbol parameter, SemanticModels models)
    {
        if (creation is not { Constructor: { } constructor, Initializer: null, Arguments: [var argument], Type: { } type } ||
            !(conversion.IsIdentity || conversion.IsObjectCreation))
        {
            return EventSourceForwardingKind.Unproven;
        }

        if (type.Is(WellKnownTypeNames.EventSourceId))
        {
            return UnchangedWhen(IsEventSourceArgument(argument.Value, parameter));
        }

        if (type.FindBase(WellKnownTypeNames.ConceptAs) is null || !new UuidConstructorForwarding(models).ReadEventSource(constructor))
        {
            return EventSourceForwardingKind.Unproven;
        }

        return ProjectsParameterText(argument, parameter) ? EventSourceForwardingKind.Text : UnchangedWhen(ForwardsConstructorArgument(argument, parameter));
    }

    static bool ProjectsParameterText(IArgumentOperation argument, IParameterSymbol parameter) =>
        argument is { InConversion.IsIdentity: true, Parameter.Type.SpecialType: SpecialType.System_String } &&
        (ProjectsGuidText(argument.Value, parameter) || (parameter.Type.Is(WellKnownTypeNames.EventSourceId) && IsParameterValue(argument.Value, parameter)));

    static bool ProjectsGuidText(IOperation operation, IParameterSymbol parameter) =>
        operation is IInvocationOperation { TargetMethod: { IsStatic: false, Parameters: [] } method, Instance: { } instance, Arguments: [] } &&
        method.ContainingType.Is("System.Guid") && string.Equals(method.Name, "ToString", StringComparison.Ordinal) && IsParameterReference(instance, parameter);

    static bool ForwardsConstructorArgument(IArgumentOperation argument, IParameterSymbol parameter) =>
        IsUnchangedArgument(argument, parameter) ||
        (argument.Value.Syntax is ExpressionSyntax expression && argument.SemanticModel is { } model &&
            UuidConstructorForwarding.ParsesUnchangedText(expression, parameter, model));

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
