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
    readonly List<Source> _evidenceSources = [];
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
        var expression = StatedSourceOf(invocation, method, semanticModel);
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

    /// <summary>
    /// Reads the source of a step for the neutral facts only, leaving everything the document is generated from untouched.
    /// </summary>
    /// <param name="invocation">The call stating an occurrence.</param>
    /// <param name="method">The resolved method.</param>
    /// <param name="semanticModel">The model resolving the source expression.</param>
    /// <param name="identities">The reader recognizing identities made on the spot.</param>
    /// <returns>
    /// The literal source, or why the source cannot be retained. Both are null for a fresh identity every other source of
    /// these steps is provably the same as.
    /// </returns>
    internal (LiteralSource? Literal, string? Failure) ReadEvidence(InvocationExpressionSyntax invocation, IMethodSymbol method, SemanticModel semanticModel, GeneratedIdentities identities)
    {
        if (StatedSourceOf(invocation, method, semanticModel, includeReadModels: true) is not { } expression)
        {
            return Unfaithful("the source of this occurrence cannot be read at the call stating it");
        }

        var source = SourceOf(expression, semanticModel);
        if ((source.ForwardingFailure ?? source.Unreadable) is { } reason)
        {
            return Unfaithful(reason);
        }

        if (source.Literal is not null && StatesProtected(expression, semanticModel, new(SymbolEqualityComparer.Default)))
        {
            return Unfaithful("its event source is marked as personal or secret data");
        }

        if (source.Literal is not null && !IsWrittenOnce(expression, semanticModel))
        {
            return Unfaithful("its event source is written again after its declaration");
        }

        var provable = source.Literal is not null || IsFresh(expression, semanticModel, identities, new(SymbolEqualityComparer.Default));
        var collapses = _evidenceSources.Exists(previous => (source.Literal is null || previous.Literal is null) && !Same(source, previous));
        _evidenceSources.Add(source);

        return provable && !collapses
            ? (source.Literal, null)
            : Unfaithful("they are not provably the same and cannot be stated as concrete for values");
    }

    /// <summary>
    /// Determines whether a step states the issued command's own source.
    /// </summary>
    /// <param name="invocation">The call stating an occurrence.</param>
    /// <param name="method">The resolved method.</param>
    /// <param name="semanticModel">The model resolving the source expression.</param>
    /// <returns>True when the stated source is provably the command's own.</returns>
    internal bool IsCommandSource(InvocationExpressionSyntax invocation, IMethodSymbol method, SemanticModel semanticModel)
    {
        if (StatedSourceOf(invocation, method, semanticModel) is not { } expression)
        {
            return false;
        }

        var source = SourceOf(expression, semanticModel);

        // A source whose value is lost on the way cannot prove that two steps state the same identity.
        return MatchesFaithfully(source, _commandSource) || MatchesFaithfully(source, _commandMemberSource);
    }

    static ExpressionSyntax? StatedSourceOf(InvocationExpressionSyntax invocation, IMethodSymbol method, SemanticModel semanticModel, bool includeReadModels = false)
    {
        var expression = CallArguments.For(invocation, method, "eventSourceId").SingleOrDefault();
        if (expression is null)
        {
            var builder = invocation.Expression.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                .FirstOrDefault(call => semanticModel.GetSymbolInfo(call).Symbol is IMethodSymbol candidate &&
                    (candidate.ReturnType.Is(WellKnownTypeNames.EventSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.CommandScenarioSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) ||
                     candidate.ReturnType.Is(WellKnownTypeNames.EventSourceWhenBuilder) ||
                     (includeReadModels && candidate.ReturnType.Is(WellKnownTypeNames.ReadModelSourceGivenBuilder))));
            if (builder is not null && semanticModel.GetSymbolInfo(builder).Symbol is IMethodSymbol builderMethod)
            {
                expression = CallArguments.For(builder, builderMethod, "eventSourceId").SingleOrDefault();
            }
        }

        return expression;
    }

    static ExpressionSyntax? DeclaredValueOf(ISymbol symbol, SyntaxReference reference) => reference.GetSyntax() switch
    {
        VariableDeclaratorSyntax variable => variable.Initializer?.Value,
        PropertyDeclarationSyntax property when symbol is IPropertySymbol => property.Initializer?.Value ?? property.ExpressionBody?.Expression,
        _ => null
    };

    static ExpressionSyntax? ReturnedBy(SyntaxNode declaration) => declaration switch
    {
        MethodDeclarationSyntax { ExpressionBody.Expression: var expression } => expression,
        MethodDeclarationSyntax { Body.Statements: [ReturnStatementSyntax { Expression: var expression }] } => expression,
        _ => null
    };

    static bool Same(Source left, Source right) =>
        left.Literal is not null && right.Literal is not null
            ? Equals(left.Literal, right.Literal)
            : left.Symbol is not null && SymbolEqualityComparer.Default.Equals(left.Symbol, right.Symbol) &&
                SymbolEqualityComparer.Default.Equals(left.Receiver, right.Receiver);

    static (LiteralSource? Literal, string? Failure) Unfaithful(string reason) =>
        (null, $"states an event source, and its event sources cannot be stated faithfully: {reason}");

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

    static bool MatchesFaithfully(Source source, Source? target) =>
        source is { ForwardingFailure: null, Unreadable: null } &&
        target is { ForwardingFailure: null, Unreadable: null } &&
        Same(source, target);

    static bool IsMarked(IParameterSymbol parameter) =>
        parameter.HasAttribute(WellKnownTypeNames.PiiAttribute) ||
        parameter.HasAttribute(WellKnownTypeNames.EncryptedAttribute) ||
        parameter.HasAttribute(WellKnownTypeNames.NotAuditedAttribute);

    static IEnumerable<IPropertySymbol> PropertiesBoundTo(IParameterSymbol parameter)
    {
        for (var type = parameter.ContainingType; type is not null; type = type.BaseType)
        {
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>()
                .Where(property => string.Equals(property.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)))
            {
                yield return property;
            }
        }
    }

    static bool ReceivesProtected(IMethodSymbol constructor, SemanticModels models)
    {
        // The value is received by every constructor it is forwarded through, and any of them can mark it.
        var chain = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        new UuidConstructorForwarding(models).ReadEventSource(constructor, chain);

        return chain.Append(constructor).Any(receiving => ReceivesMarked(receiving, models.ProtectedConcepts.Protects));
    }

    static IEnumerable<IMethodSymbol> ConversionsOf(ExpressionSyntax expression, SemanticModel model) =>
        new[] { model.GetConversion(expression).MethodSymbol, expression is CastExpressionSyntax ? model.GetSymbolInfo(expression).Symbol as IMethodSymbol : null }
            .OfType<IMethodSymbol>();

    static bool ReceivesMarked(IMethodSymbol constructor, Func<IPropertySymbol, bool> protects) =>
        constructor.Parameters.Any(parameter => IsMarked(parameter) || PropertiesBoundTo(parameter).Any(protects));

    static (LiteralSource? Literal, string? Failure) HeldLiteralOf(ISymbol symbol, HeldValues held, Compilation compilation, SemanticModels models) =>
        held.InitializerOf(symbol, compilation) is { } initializer && models.For(initializer.SyntaxTree) is { } model
            ? LiteralOf(initializer, model, models)
            : (null, null);

    bool IsWrittenOnce(ExpressionSyntax expression, SemanticModel model) =>
        model.GetSymbolInfo(MappingSourceReader.Unwrap(expression)).Symbol is not { } symbol || symbol is not (IFieldSymbol or ILocalSymbol or IPropertySymbol) ||
        HeldFor(model).IsOnlyDeclared(symbol);

    bool StatesProtected(ExpressionSyntax expression, SemanticModel model, HashSet<ISymbol> followed)
    {
        var protectedConcepts = ModelsFor(model).ProtectedConcepts;
        foreach (var node in expression.DescendantNodesAndSelf().OfType<ExpressionSyntax>())
        {
            if (model.GetTypeInfo(node).Type is INamedTypeSymbol type && protectedConcepts.Contains(type))
            {
                return true;
            }

            var symbol = model.GetSymbolInfo(node).Symbol;
            if (symbol is IPropertySymbol property && protectedConcepts.Protects(property))
            {
                return true;
            }

            if (node is BaseObjectCreationExpressionSyntax && symbol is IMethodSymbol constructor && ReceivesProtected(constructor, ModelsFor(model)))
            {
                return true;
            }

            if (ConversionsOf(node, model).Any(conversion => ConvertsProtected(conversion, ModelsFor(model), followed)))
            {
                return true;
            }

            if (symbol is IFieldSymbol or ILocalSymbol or IPropertySymbol && followed.Add(symbol) &&
                symbol.DeclaringSyntaxReferences.Select(reference => DeclaredValueOf(symbol, reference)).OfType<ExpressionSyntax>()
                    .Any(value => ModelsFor(model).For(value.SyntaxTree) is { } declaring && StatesProtected(value, declaring, followed)))
            {
                return true;
            }
        }

        return false;
    }

    bool ConvertsProtected(IMethodSymbol conversion, SemanticModels models, HashSet<ISymbol> followed)
    {
        var declared = models.SourceOf(conversion) ?? conversion;

        return (declared.ReturnType is INamedTypeSymbol type && models.ProtectedConcepts.Contains(type)) || declared.Parameters.Any(IsMarked) ||
            (followed.Add(declared) &&
                declared.DeclaringSyntaxReferences.Select(reference => ValuePreservingConversions.ReturnedExpression(reference.GetSyntax())).OfType<ExpressionSyntax>()
                    .Any(returned => models.For(returned.SyntaxTree) is { } declaring && StatesProtected(returned, declaring, followed)));
    }

    /// <summary>
    /// Stricter than <see cref="GeneratedIdentities.Yields(ExpressionSyntax, SemanticModel)"/>, which the document generator relies on: a stable local
    /// counts, and a factory declared in source has to show that what it returns is made on the spot.
    /// </summary>
    /// <param name="expression">The source expression.</param>
    /// <param name="model">The model of the tree it lives in.</param>
    /// <param name="identities">The reader recognizing identities made on the spot.</param>
    /// <param name="followed">The members and factories already followed.</param>
    /// <returns>True when the expression is proven to yield a fresh identity.</returns>
    bool IsFresh(ExpressionSyntax expression, SemanticModel model, GeneratedIdentities identities, HashSet<ISymbol> followed)
    {
        expression = MappingSourceReader.Unwrap(expression);
        if (expression is InvocationExpressionSyntax invocation)
        {
            return identities.Yields(invocation, model) && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol factory &&
                IsProvenFactory(factory, model, identities, followed);
        }

        // Every alias has to be stable, because a later write can replace the identity it was declared with.
        return expression is IdentifierNameSyntax or MemberAccessExpressionSyntax &&
            model.GetSymbolInfo(expression).Symbol is (IFieldSymbol or ILocalSymbol or IPropertySymbol) and { } symbol &&
            followed.Add(symbol) &&
            HeldFor(model).IsStable(symbol, model.Compilation) && HeldFor(model).IsOnlyDeclared(symbol) &&
            symbol.DeclaringSyntaxReferences.Select(reference => DeclaredValueOf(symbol, reference)).OfType<ExpressionSyntax>()
                .Any(value => ModelsFor(model).For(value.SyntaxTree) is { } declaring && IsFresh(value, declaring, identities, followed));
    }

    bool IsProvenFactory(IMethodSymbol factory, SemanticModel model, GeneratedIdentities identities, HashSet<ISymbol> followed)
    {
        var models = ModelsFor(model);
        var declared = models.SourceOf(factory) ?? factory;
        if (declared.DeclaringSyntaxReferences.Length == 0)
        {
            // Without source, only the platform and the framework are known to make a new value.
            return declared.ContainingType.Is("System.Guid") || declared.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal);
        }

        return followed.Add(declared) && declared.DeclaringSyntaxReferences is [var reference] &&
            ReturnedBy(reference.GetSyntax()) is { } returned && models.For(returned.SyntaxTree) is { } declaring &&
            IsNewlyMade(returned, declaring, identities, followed);
    }

    bool IsNewlyMade(ExpressionSyntax expression, SemanticModel model, GeneratedIdentities identities, HashSet<ISymbol> followed)
    {
        if (ValuePreservingConversions.UnprovenEventSourceConversion(expression, model, ModelsFor(model)) is not null)
        {
            return false;
        }

        expression = MappingSourceReader.Unwrap(expression);
        var symbol = model.GetSymbolInfo(expression).Symbol as IMethodSymbol;

        return expression switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } when string.Equals(symbol?.Name, "ToString", StringComparison.Ordinal) && symbol!.ContainingType.Is("System.Guid") =>
                IsNewlyMade(access.Expression, model, identities, followed),
            InvocationExpressionSyntax invocation when symbol is not null && identities.Yields(invocation, model) =>
                IsProvenFactory(symbol, model, identities, followed),
            BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [var argument], Initializer: null } when symbol is not null &&
                new UuidConstructorForwarding(ModelsFor(model)).ReadEventSource(symbol) =>
                IsNewlyMade(argument.Expression, model, identities, followed),
            _ => false
        };
    }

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
        var held = HeldFor(semanticModel);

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

    HeldValues HeldFor(SemanticModel model)
    {
        var held = heldValues;
        if (held is null && !_held.TryGetValue(model.Compilation, out held))
        {
            _held[model.Compilation] = held = new(ModelsFor(model));
        }

        return held;
    }

    sealed record Source(ISymbol? Symbol, ISymbol? Receiver, LiteralSource? Literal, string? Unreadable, string? ForwardingFailure);
}
