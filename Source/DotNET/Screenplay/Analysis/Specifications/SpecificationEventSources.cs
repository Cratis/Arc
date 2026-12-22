// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Retains concrete occurrence sources and prevents unrelated computed sources from collapsing into one.
/// </summary>
/// <param name="sourceModels">The models resolving initializers across specification projects.</param>
/// <param name="heldValues">The held values cached for the analysis.</param>
internal class SpecificationEventSources(SemanticModels? sourceModels = null, HeldValues? heldValues = null)
{
    readonly List<Source> _sources = [];
    readonly Dictionary<Compilation, HeldValues> _held = [];
    bool _commandScenario;
    Source? _commandSource;
    Source? _commandMemberSource;

    /// <summary>
    /// Gets the input identifier used to compare the issued command's occurrences.
    /// </summary>
    public string? CommandIdentifier { get; private set; }

    /// <summary>
    /// Gets whether the command scenario stated an explicit occurrence source.
    /// </summary>
    public bool HasExplicitCommandSources { get; private set; }

    /// <summary>
    /// Gets whether an explicit occurrence source could not be compared with the issued command's identity.
    /// </summary>
    public bool HasUnresolvedCommandSources { get; private set; }

    /// <summary>
    /// Reads the identity argument of the issued command before comparing its occurrences.
    /// </summary>
    /// <param name="command">The issued command type.</param>
    /// <param name="creation">The command construction.</param>
    /// <param name="model">The model resolving the construction.</param>
    /// <param name="draft">The scenario collecting the occurrences.</param>
    /// <param name="receiver">The stable held command issued by the step, if any.</param>
    /// <param name="compilation">The compilation containing possible writes to the held command.</param>
    public void ReadCommand(INamedTypeSymbol command, BaseObjectCreationExpressionSyntax creation, SemanticModel model, SpecificationDraft draft, ISymbol? receiver = null, Compilation? compilation = null)
    {
        _commandScenario = true;
        CommandIdentifier = new CommandIdentifierReader(ModelsFor(model), new ScreenplayDiagnostics()).Read(command, command.Name);
        var constructor = model.GetSymbolInfo(creation).Symbol as IMethodSymbol;
        var stated = SpecificationValues.Stated(creation, constructor)
            .Where(value => string.Equals(value.Name, CommandIdentifier, StringComparison.OrdinalIgnoreCase)).ToList();
        var identifier = command.GetMembers().OfType<IPropertySymbol>().SingleOrDefault(property => property.Name == CommandIdentifier);
        _commandSource = stated is [var value] ? SourceOf(value.Expression, model, identifier?.Type) : null;
        if (_commandSource?.ForwardingFailure is { } reason)
        {
            draft.CannotRead($"its event sources cannot be stated faithfully: {reason}");
            return;
        }
        if (receiver is not null && compilation is not null && identifier is not null &&
            heldValues?.IsStable(receiver, compilation) == true && heldValues.IsStable(identifier, compilation))
        {
            _commandMemberSource = new(identifier, receiver, null, null, null);
        }
    }

    /// <summary>
    /// Reads a source from an append, assertion, or fluent event-source builder.
    /// </summary>
    /// <param name="invocation">The call stating an occurrence.</param>
    /// <param name="method">The resolved method.</param>
    /// <param name="semanticModel">The model resolving the source expression.</param>
    /// <param name="draft">The scenario collecting the occurrences.</param>
    /// <param name="requireLiteral">Whether explicit routing requires a literal even when it matches the command's source.</param>
    /// <returns>The concrete source, or null for a shared symbolic source.</returns>
    public LiteralSource? Read(InvocationExpressionSyntax invocation, IMethodSymbol method, SemanticModel semanticModel, SpecificationDraft draft, bool requireLiteral = false)
    {
        var expression = CallArguments.For(invocation, method, "eventSourceId").SingleOrDefault();
        if (expression is null)
        {
            var builder = invocation.Expression.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                .FirstOrDefault(call => semanticModel.GetSymbolInfo(call).Symbol is IMethodSymbol candidate &&
                    (candidate.ReturnType.Is(WellKnownTypeNames.EventSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.CommandScenarioSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.EventSourceWhenBuilder)));
            if (builder is not null && semanticModel.GetSymbolInfo(builder).Symbol is IMethodSymbol builderMethod)
            {
                expression = CallArguments.For(builder, builderMethod, "eventSourceId").SingleOrDefault();
            }
        }

        if (expression is null)
        {
            return null;
        }

        var source = SourceOf(expression, semanticModel);
        if (source.ForwardingFailure is { } forwardingFailure)
        {
            draft.CannotRead($"its event sources cannot be stated faithfully: {forwardingFailure}");
            return null;
        }

        if (_commandScenario)
        {
            return ReadCommandSource(source, requireLiteral);
        }

        if (source.Unreadable is { } reason)
        {
            draft.CannotRead($"its event sources cannot be stated faithfully: {reason}");
        }

        if (_sources.Exists(previous => !(source.Literal is not null && previous.Literal is not null) && !Same(source, previous)))
        {
            draft.CannotRead("its event sources cannot be stated faithfully: they are not provably the same and cannot be stated as concrete for values");
        }

        _sources.Add(source);

        return source.Literal;
    }

    /// <summary>
    /// Reads a concrete scalar occurrence value without following held members.
    /// </summary>
    /// <param name="expression">The literal or concept construction.</param>
    /// <param name="model">The model resolving the value.</param>
    /// <param name="models">The models resolving concept declarations.</param>
    /// <returns>The literal, or null when the value is computed or forwarding is unproven.</returns>
    internal static LiteralSource? ReadLiteral(ExpressionSyntax expression, SemanticModel model, SemanticModels models) => LiteralOf(expression, model, models).Literal;

    static bool Same(Source left, Source right) =>
        left.Literal is not null && right.Literal is not null
            ? Equals(left.Literal, right.Literal)
            : left.Symbol is not null && SymbolEqualityComparer.Default.Equals(left.Symbol, right.Symbol) &&
                SymbolEqualityComparer.Default.Equals(left.Receiver, right.Receiver);

    static (LiteralSource? Literal, string? Failure) LiteralOf(ExpressionSyntax expression, SemanticModel semanticModel, SemanticModels models)
    {
        if (ValuePreservingConversions.UnprovenEventSourceConversion(expression, semanticModel, models) is { } conversion)
        {
            return (null, $"it cannot prove that the conversion declared by '{conversion.ContainingType.Name}' forwards its value unchanged");
        }

        var (literal, failure) = LiteralValueOf(expression, semanticModel, models);
        return (CanonicalUuid(literal, IsUuidExpression(expression, semanticModel)), failure);
    }

    static (LiteralSource? Literal, string? Failure) LiteralValueOf(ExpressionSyntax expression, SemanticModel semanticModel, SemanticModels models)
    {
        var constant = semanticModel.GetConstantValue(expression);
        if (constant.HasValue)
        {
            return (ScalarLiteral(constant.Value), null);
        }

        if (WrappedOperand(expression) is { } operand)
        {
            return LiteralValueOf(operand, semanticModel, models);
        }

        if (expression is BaseObjectCreationExpressionSyntax creation && ConceptTypeOf(creation, semanticModel) is { } concept)
        {
            return ConstructedLiteral(creation, concept, semanticModel, models);
        }

        if (UuidComparisonOperands.TextArgument(expression, semanticModel) is { } guidText &&
            semanticModel.GetConstantValue(guidText) is { HasValue: true, Value: string value } &&
            Guid.TryParse(value, out var guid))
        {
            return (new(guid.ToString("D")), null);
        }

        return (null, null);
    }

    static LiteralSource? ScalarLiteral(object? value) => value switch
    {
        string or bool or int or long or float or double or decimal => new(value),
        sbyte or byte or short or ushort => new(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)),
        uint number => new((long)number),
        ulong number when number <= 9007199254740991UL => new((long)number),
        _ => null
    };

    static bool IsUuidExpression(ExpressionSyntax expression, SemanticModel model)
    {
        var type = model.GetTypeInfo(expression);
        return UuidComparisonOperands.IsUuid(type.Type) || UuidComparisonOperands.IsUuid(type.ConvertedType) ||
            (WrappedOperand(expression) is { } operand && IsUuidExpression(operand, model));
    }

    static ExpressionSyntax? WrappedOperand(ExpressionSyntax expression) => expression switch
    {
        CastExpressionSyntax cast => cast.Expression,
        ParenthesizedExpressionSyntax parentheses => parentheses.Expression,
        PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppress => suppress.Operand,
        _ => null
    };

    static LiteralSource? CanonicalUuid(LiteralSource? literal, bool isUuid) =>
        isUuid && literal is { Value: string text } && Guid.TryParse(text, out var guid) ? new(guid.ToString("D")) : literal;

    static ITypeSymbol? ConceptTypeOf(BaseObjectCreationExpressionSyntax creation, SemanticModel model)
    {
        var type = model.GetTypeInfo(creation).Type;
        return type.Is(WellKnownTypeNames.EventSourceId) || type?.FindBase(WellKnownTypeNames.ConceptAs) is not null ? type : null;
    }

    static (LiteralSource? Literal, string? Failure) ConstructedLiteral(BaseObjectCreationExpressionSyntax creation, ITypeSymbol concept, SemanticModel model, SemanticModels models)
    {
        if (creation is { ArgumentList.Arguments: [var argument], Initializer: null } &&
            model.GetSymbolInfo(creation).Symbol is IMethodSymbol constructor && new UuidConstructorForwarding(models).ReadEventSource(constructor))
        {
            var (literal, failure) = LiteralOf(argument.Expression, model, models);
            return (CanonicalUuid(literal, UuidComparisonOperands.IsUuid(concept)), failure);
        }

        return (null, $"it cannot prove that the constructor of '{concept.Name}' forwards its value unchanged");
    }

    static Source NormalizeUuid(Source source, ITypeSymbol? type, ExpressionSyntax expression, SemanticModel model)
    {
        if (!UuidComparisonOperands.IsUuid(type) && !IsUuidExpression(expression, model))
        {
            return source;
        }

        // Converting held text to a GUID does not preserve the string event-source identity.
        var symbol = model.GetTypeInfo(MappingSourceReader.Unwrap(expression)).Type?.SpecialType == SpecialType.System_String ? null : source.Symbol;
        return source with { Literal = CanonicalUuid(source.Literal, isUuid: true), Symbol = symbol };
    }

    static bool Matches(Source source, Source? target) => target is not null && Same(source, target);

    static (LiteralSource? Literal, string? Failure) HeldLiteralOf(ISymbol symbol, HeldValues held, Compilation compilation, SemanticModels models) =>
        held.InitializerOf(symbol, compilation) is { } initializer && models.For(initializer.SyntaxTree) is { } model
            ? LiteralOf(initializer, model, models)
            : (null, null);

    LiteralSource? ReadCommandSource(Source source, bool requireLiteral)
    {
        HasExplicitCommandSources = true;
        _sources.Add(source);
        if (Matches(source, _commandSource) || Matches(source, _commandMemberSource))
        {
            return requireLiteral ? source.Literal : null;
        }

        HasUnresolvedCommandSources |= source.Literal is null;

        return source.Literal;
    }

    Source SourceOf(ExpressionSyntax expression, SemanticModel semanticModel, ITypeSymbol? expectedType = null)
    {
        var type = expectedType ?? semanticModel.GetTypeInfo(expression).Type ?? semanticModel.GetTypeInfo(expression).ConvertedType;
        var models = ModelsFor(semanticModel);
        var (literal, forwardingFailure) = LiteralOf(expression, semanticModel, models);
        if (forwardingFailure is not null)
        {
            return new(null, null, null, null, forwardingFailure);
        }

        var unwrapped = MappingSourceReader.Unwrap(expression);
        var symbol = unwrapped is IdentifierNameSyntax or MemberAccessExpressionSyntax
            ? semanticModel.GetSymbolInfo(unwrapped).Symbol
            : null;
        var held = heldValues;
        if (held is null && !_held.TryGetValue(semanticModel.Compilation, out held))
        {
            _held[semanticModel.Compilation] = held = new(models);
        }

        ISymbol? receiver = null;
        string? unreadable = null;
        if (symbol is { IsStatic: false } && unwrapped is MemberAccessExpressionSyntax access &&
            MappingSourceReader.Unwrap(access.Expression) is not ThisExpressionSyntax)
        {
            var target = MappingSourceReader.Unwrap(access.Expression);
            receiver = target is IdentifierNameSyntax ? semanticModel.GetSymbolInfo(target).Symbol : null;
            if (receiver is null || !held.IsStable(receiver, semanticModel.Compilation))
            {
                unreadable = "its event source uses an instance receiver that is not provably stable";
                symbol = null;
            }
        }

        if (symbol is not (IFieldSymbol or ILocalSymbol or IPropertySymbol))
        {
            symbol = null;
        }
        else if (!held.IsStable(symbol, semanticModel.Compilation))
        {
            unreadable = $"its event source '{symbol.Name}' is reassigned or has a computed getter, so repeated references do not prove the same value";
            symbol = null;
        }

        if (literal is null && symbol is not null)
        {
            (literal, forwardingFailure) = HeldLiteralOf(symbol, held, semanticModel.Compilation, models);
        }

        return NormalizeUuid(new(symbol, receiver, literal, unreadable, forwardingFailure), type, expression, semanticModel);
    }

    SemanticModels ModelsFor(SemanticModel model) => sourceModels ?? new([model.Compilation]);

    sealed record Source(ISymbol? Symbol, ISymbol? Receiver, LiteralSource? Literal, string? Unreadable, string? ForwardingFailure);
}
