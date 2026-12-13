// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable MA0127 // String constants in syntax patterns are matched ordinally.

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

internal sealed partial class StageAppendScenario
{
    static bool PassesGuard(LiteralSource value, string method) => method switch
    {
        "TryText" => value.Value is string text && IsNonemptyNfc(text),
        "TryInteger" => value is RenderedNumericLiteral { Number: >= -9007199254740991 and <= 9007199254740991 },
        _ => false
    };

    static bool IsNonemptyNfc(string text)
    {
        var remaining = text.AsSpan();
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(remaining, out _, out var consumed) != OperationStatus.Done)
            {
                return false;
            }
            remaining = remaining[consumed..];
        }
        return text.Length > 0 && text.IsNormalized();
    }

    static bool PlainEvent(INamedTypeSymbol eventType) => EventReader.IsEvent(eventType) &&
        eventType.DeclaringSyntaxReferences is [var reference] && reference.GetSyntax() is RecordDeclarationSyntax { BaseList: null, Members.Count: 0 };

    IReadOnlyList<StageAppendOutcome.Append>? ReadSplit(List<InvocationExpressionSyntax> facts, string source)
    {
        if (facts is not [var first, var second] || ReadSplitFact(first, source) is not { } a || ReadSplitFact(second, source) is not { } b)
        {
            return null;
        }

        // Two existential assertions describe one expectation only when the handler can append at most one event.
        if (IsTrue(a.Predicate.Body as ExpressionSyntax) == IsTrue(b.Predicate.Body as ExpressionSyntax) ||
            !SymbolEqualityComparer.Default.Equals(a.Type, b.Type) || !HasSingleAppend(a.Type))
        {
            return null;
        }
        var (predicate, comparison) = IsTrue(a.Predicate.Body as ExpressionSyntax) ? (b.Predicate, second) : (a.Predicate, first);
        return ReadSplitValue(a.Type, predicate) is { } value ? [new(a.Type, [value], comparison.GetLocation(), null)] : null;
    }

    PropertyMappingModel? ReadSplitValue(INamedTypeSymbol eventType, SimpleLambdaExpressionSyntax predicate)
    {
        if (predicate.Body is not BinaryExpressionSyntax equality ||
            EqualityProperty(equality, predicate.Parameter) is not { Type.SpecialType: SpecialType.System_String } property ||
            eventType.DeclaredProperties().ToList() is not [var onlyProperty] || !SymbolEqualityComparer.Default.Equals(property, onlyProperty))
        {
            return null;
        }
        return FixtureLiteral(equality.Right, property.Type) is { } value ? new(property.Name, value) : null;
    }

    (INamedTypeSymbol Type, SimpleLambdaExpressionSyntax Predicate)? ReadSplitFact(InvocationExpressionSyntax call, string source) =>
        SplitEventType(call) is { } type && call.ArgumentList.Arguments is
            [{ NameColon: null, Expression: var id }, { NameColon: null, Expression: SimpleLambdaExpressionSyntax { Body: ExpressionSyntax } lambda }] &&
        FixtureLiteral(id, model.Compilation.GetSpecialType(SpecialType.System_String)) is { Value: string asserted } && asserted == source ? (type, lambda) : null;

    INamedTypeSymbol? SplitEventType(InvocationExpressionSyntax call) =>
        call.Parent is AwaitExpressionSyntax && CallIs(call, "ShouldHaveAppendedEvent", AppendAssertion) && Receiver(call) is { } receiver && IsScenario(receiver) &&
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { TypeArguments: [var issued, INamedTypeSymbol type] } &&
        SymbolEqualityComparer.Default.Equals(issued, command) ? type : null;

    IPropertySymbol? EqualityProperty(BinaryExpressionSyntax equality, ParameterSyntax parameter) =>
        equality.IsKind(SyntaxKind.EqualsExpression) && equality.Left is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member &&
        model.GetDeclaredSymbol(parameter) is { } symbol && SameSymbol(receiver, symbol) ? model.GetSymbolInfo(member).Symbol as IPropertySymbol : null;

    bool HasSingleAppend(INamedTypeSymbol eventType)
    {
        if (!PlainEvent(eventType) || command.GetMembers(CommandReader.HandleMethod) is not [IMethodSymbol { IsStatic: false, Parameters.Length: 0 } handler] ||
            HandlerBodies.Of(handler).ToList() is not [var body] || models.For(body.SyntaxTree) is not { } binding)
        {
            return false;
        }

        if (body is BaseObjectCreationExpressionSyntax direct)
        {
            return SafePayload(direct, eventType, binding) || SafeEnvelope(direct, eventType, binding, null);
        }

        return body is BlockSyntax { Statements: [IfStatementSyntax { Condition: PrefixUnaryExpressionSyntax { Operand: InvocationExpressionSyntax guard } },
            ReturnStatementSyntax { Expression: var success }] } && ReadGuard(guard, binding) is { } local && success is not null &&
            StageStreamIdGuard.Payload(success, "FromT0", binding) is BaseObjectCreationExpressionSyntax wrapper && SafeEnvelope(wrapper, eventType, binding, local);
    }

    ILocalSymbol? ReadGuard(InvocationExpressionSyntax guard, SemanticModel binding)
    {
        if (StageStreamIdGuard.GuardOf(guard) is null || guard.ArgumentList.Arguments is not [{ Expression: var input }, { Expression: DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax output } }] ||
            binding.GetSymbolInfo(guard).Symbol is not IMethodSymbol { Name: "TryInteger" or "TryText" } method || !MatchesCodec(method, binding) ||
            CommandProperty(input, binding) is not { } property || !_inputs.TryGetValue(property.Name, out var value) ||
            !PassesGuard(value, method.Name) || !new StageStreamIdGuard(binding, checkedProductions: true).Rejects(guard, method.Name, property.Name))
        {
            return null;
        }

        return binding.GetDeclaredSymbol(output) as ILocalSymbol;
    }

    bool SafeEnvelope(BaseObjectCreationExpressionSyntax wrapper, INamedTypeSymbol eventType, SemanticModel binding, ILocalSymbol? local)
    {
        if (ExplicitEventDestination.Read(wrapper, binding) is not { } envelope || !SafePayload(envelope.Event, eventType, binding) ||
            CommandProperty(envelope.Destination, binding) is not { } property ||
            _identifier != property.Name)
        {
            return false;
        }

        return wrapper.Initializer?.Expressions.ToList() switch
        {
            [AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "EventStreamId" }, Right: var key }] => SafeKey(key, binding, local),
            [AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "EventSource" }, Right: TypeOfExpressionSyntax },
             AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "EventStream" }, Right: MemberAccessExpressionSyntax stream }] =>
                local is null && binding.GetSymbolInfo(stream).Symbol is IFieldSymbol { IsConst: true },
            _ => false
        };
    }

    bool SafeKey(ExpressionSyntax key, SemanticModel binding, ILocalSymbol? local)
    {
        if (local is null)
        {
            return key.IsKind(SyntaxKind.StringLiteralExpression);
        }

        if (SymbolEqualityComparer.Default.Equals(binding.GetSymbolInfo(key).Symbol, local))
        {
            return true;
        }

        return key is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: InvocationExpressionSyntax uuid }, { Expression: IdentifierNameSyntax text }] } &&
            binding.GetSymbolInfo(key).Symbol is IMethodSymbol { Name: "Composite" } composite && MatchesCodec(composite, binding) &&
            SymbolEqualityComparer.Default.Equals(binding.GetSymbolInfo(text).Symbol, local) &&
            IsUuid(uuid, binding) && uuid.ArgumentList.Arguments is [{ Expression: var input }] && CommandProperty(input, binding) is not null;
    }

    bool IsUuid(InvocationExpressionSyntax call, SemanticModel binding) =>
        binding.GetSymbolInfo(call).Symbol is IMethodSymbol { Name: "Uuid" } uuid && MatchesCodec(uuid, binding);

    bool MatchesCodec(IMethodSymbol method, SemanticModel binding) =>
        method.ContainingNamespace.ContainingNamespace.GetNamespaceMembers().SingleOrDefault(space => space.Name == "EventSources") is { } sources &&
        StageStreamIdCodecs.Matches(method, binding, command, sources);

    bool SafePayload(BaseObjectCreationExpressionSyntax creation, INamedTypeSymbol eventType, SemanticModel binding) =>
        SymbolEqualityComparer.Default.Equals(binding.GetTypeInfo(creation).Type, eventType) &&
        creation.Initializer is null && creation.ArgumentList is { } arguments && arguments.Arguments.All(argument =>
            argument.Expression.IsKind(SyntaxKind.StringLiteralExpression) || CommandProperty(argument.Expression, binding) is { Type.SpecialType: SpecialType.System_String });

    IPropertySymbol? CommandProperty(ExpressionSyntax input, SemanticModel binding)
    {
        if (input is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Value", Expression: IdentifierNameSyntax concept } &&
            binding.GetTypeInfo(concept).Type is INamedTypeSymbol type && type.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [var backing] } &&
            MappingSourceReader.IsExactStageConcept(type, backing, out _))
        {
            input = concept;
        }

        return RenderedCommandSpecification.IsCommandParameterProperty(input, command, binding) ? binding.GetSymbolInfo(input).Symbol as IPropertySymbol : null;
    }
}
