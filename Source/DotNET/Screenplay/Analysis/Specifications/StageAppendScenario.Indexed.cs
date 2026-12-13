// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Emission.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable MA0127 // String constants in syntax patterns are matched ordinally.

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

internal sealed partial class StageAppendScenario
{
    const string EventContext = "Cratis.Chronicle.Events.EventContext";
    const string EventStreamId = "Cratis.Chronicle.Events.EventStreamId";

    static bool IsCompleteCount(int positions, int? asserted) => asserted is null ? positions == 1 : positions == asserted && positions >= 2;

    List<StageAppendOutcome.Append>? ReadIndexed(List<InvocationExpressionSyntax> facts, string source)
    {
        if (GroupByPosition(facts) is not { } grouped || !IsCompleteCount(grouped.Positions.Count, grouped.Count))
        {
            return null;
        }
        var (positions, count) = grouped;
        var events = new List<StageAppendOutcome.Append>();
        for (var index = 0; index < positions.Count; index++)
        {
            if (!positions.TryGetValue(index, out var group) || ReadPosition(group, source, index) is not { } append ||
                (count is null && !HasSingleAppend(append.Type)))
            {
                return null;
            }
            events.Add(append);
        }
        return events;
    }

    (Dictionary<int, List<InvocationExpressionSyntax>> Positions, int? Count)? GroupByPosition(List<InvocationExpressionSyntax> facts)
    {
        var positions = new Dictionary<int, List<InvocationExpressionSyntax>>();
        int? count = null;
        foreach (var fact in facts)
        {
            if (IsCount(fact, out var expected))
            {
                if (count is not null)
                {
                    return null;
                }
                count = expected;
                continue;
            }

            if (fact.DescendantNodes().OfType<ElementAccessExpressionSyntax>().Select(PositionOf).Distinct().ToList() is not [int position])
            {
                return null;
            }
            if (!positions.TryGetValue(position, out var group))
            {
                positions.Add(position, group = []);
            }
            group.Add(fact);
        }

        return (positions, count);
    }

    StageAppendOutcome.Append? ReadPosition(List<InvocationExpressionSyntax> facts, string source, int index)
    {
        var types = facts.Select(fact => IndexedContent(fact, index)).OfType<INamedTypeSymbol>().ToList();
        var sources = facts.Where(fact => IsIndexedSource(fact, source, index)).ToList();
        var streams = facts.Select(fact => ReadStream(fact, index)).OfType<SpecificationEventRouteModel>().ToList();
        return facts.Count == 3 && types is [var type] && sources is [var id] && streams is [var stream]
            ? new(type, [], id.GetLocation(), stream) : null;
    }

    INamedTypeSymbol? IndexedContent(InvocationExpressionSyntax fact, int index)
    {
        if (TrueAssertion(fact) is not BinaryExpressionSyntax test || !test.IsKind(SyntaxKind.IsExpression) ||
            test.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Content", Expression: var @event } ||
            !IsIndexedEvent(@event, index) || model.GetTypeInfo(test.Right).Type is not INamedTypeSymbol type || !EventReader.IsEvent(type))
        {
            return null;
        }
        return type.DeclaredProperties().Any() ? null : type;
    }

    bool IsIndexedSource(InvocationExpressionSyntax fact, string source, int index) =>
        CallIs(fact, "ShouldEqual", Equality) && Receiver(fact) is { } receiver && IsContext(receiver, "EventSourceId", index) &&
        fact.ArgumentList.Arguments is [{ NameColon: null, Expression: CastExpressionSyntax cast }] &&
        model.GetTypeInfo(cast).Type.Is(WellKnownTypeNames.EventSourceId) &&
        FixtureLiteral(cast.Expression, model.Compilation.GetSpecialType(SpecialType.System_String)) is { Value: string asserted } && asserted == source;

    SpecificationEventRouteModel? ReadStream(InvocationExpressionSyntax fact, int index)
    {
        if (TrueAssertion(fact) is not BinaryExpressionSyntax { Left: BinaryExpressionSyntax { Left: BinaryExpressionSyntax prefix } firstTwo } all ||
            !all.IsKind(SyntaxKind.LogicalAndExpression) || !firstTwo.IsKind(SyntaxKind.LogicalAndExpression) ||
            !prefix.IsKind(SyntaxKind.LogicalAndExpression) || !IsTrue(prefix.Left) ||
            ContextEquals(prefix.Right, "EventSourceType", index) is not LiteralExpressionSyntax storedSource ||
            !storedSource.IsKind(SyntaxKind.StringLiteralExpression) ||
            ContextEquals(firstTwo.Right, "EventStreamType", index) is not MemberAccessExpressionSyntax stream ||
            ContextEquals(all.Right, "EventStreamId", index) is not { } key)
        {
            return null;
        }
        return ReadOwnedStream(storedSource.Token.ValueText, stream, key);
    }

    SpecificationEventRouteModel? ReadOwnedStream(string storedSource, MemberAccessExpressionSyntax stream, ExpressionSyntax key)
    {
        if (model.GetSymbolInfo(stream).Symbol is not IFieldSymbol { IsConst: true, ConstantValue: string storedStream } field ||
            EventSourceNames.StoredSource(field.ContainingType) != storedSource ||
            StageEventSourceDeclarations.ReadDefinition(field.ContainingType, model.Compilation, models, new TypeRegistry()) is not { } source ||
            source.Streams.SingleOrDefault(candidate => candidate.Identity.StoredStream == storedStream) is not { } route)
        {
            return null;
        }

        var fixture = new SpecificationEventRouteModel(route.Source, route.Stream, null) { StoredSource = storedSource, StoredStream = storedStream };
        if (route.StreamIdParts.Count != 0)
        {
            return CompositeParts(key, route) is { } parts ? fixture with { StreamIdParts = parts } : null;
        }
        if (route.StreamIdType is { Name: ScreenplayPrimitiveTypes.String })
        {
            return TextKey(key) is { } text ? fixture with { StreamId = text } : null;
        }
        return route.StreamIdType is null && key is MemberAccessExpressionSyntax &&
            model.GetSymbolInfo(key).Symbol is { Name: "Default", ContainingType: var owner } && owner.Is(EventStreamId) ? fixture : null;
    }

    List<PropertyMappingModel>? CompositeParts(ExpressionSyntax key, CommandRouteModel route)
    {
        if (key is not InvocationExpressionSyntax call || model.GetSymbolInfo(call).Symbol is not IMethodSymbol { Name: "Composite" } codec ||
            !MatchesCodec(codec, model) || call.ArgumentList.Arguments.Count != route.StreamIdParts.Count)
        {
            return null;
        }
        var parts = new List<PropertyMappingModel>();
        foreach (var (parameter, argument) in route.StreamIdParts.Zip(call.ArgumentList.Arguments))
        {
            var expression = argument.Expression;
            var value = parameter.Type.Name switch
            {
                ScreenplayPrimitiveTypes.String => TextKey(expression),
                ScreenplayPrimitiveTypes.Uuid when expression is InvocationExpressionSyntax uuid && IsUuid(uuid, model) && uuid.ArgumentList.Arguments is [{ Expression: var parsed }] =>
                    FixtureLiteral(parsed, model.Compilation.GetTypeByMetadataName("System.Guid")!),
                _ => null
            };
            if (argument.NameColon is not null || value is null)
            {
                return null;
            }
            parts.Add(new(parameter.Name, value));
        }
        return parts;
    }

    LiteralSource? TextKey(ExpressionSyntax key) =>
        key.IsKind(SyntaxKind.StringLiteralExpression) && FixtureLiteral(key, model.Compilation.GetSpecialType(SpecialType.System_String)) is { Value: string text } value &&
        IsNonemptyNfc(text) ? value : null;

    ExpressionSyntax? ContextEquals(ExpressionSyntax expression, string property, int index) =>
        expression is BinaryExpressionSyntax equality && equality.IsKind(SyntaxKind.EqualsExpression) && IsContext(equality.Left, property, index) ? equality.Right : null;

    bool IsContext(ExpressionSyntax expression, string property, int index) =>
        expression is MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Context", Expression: var @event } } &&
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol member && member.Name == property && member.ContainingType.Is(EventContext) && IsIndexedEvent(@event, index);

    bool IsIndexedEvent(ExpressionSyntax expression, int index) =>
        expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Event", Expression: ElementAccessExpressionSyntax element } &&
        PositionOf(element) == index && model.GetSymbolInfo(expression).Symbol is IPropertySymbol member && member.ContainingType.Is("Cratis.Chronicle.EventSequences.AppendedEventWithResult");

    ExpressionSyntax? TrueAssertion(InvocationExpressionSyntax fact) =>
        CallIs(fact, "ShouldBeTrue", Equality) && fact.ArgumentList.Arguments.Count == 0 && Receiver(fact) is ParenthesizedExpressionSyntax receiver ? receiver.Expression : null;

    bool IsCount(InvocationExpressionSyntax fact, out int? count)
    {
        count = null;
        if (CallIs(fact, "ShouldEqual", Equality) && Receiver(fact) is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Count", Expression: var appends } &&
            IsAppends(appends) && fact.ArgumentList.Arguments is [{ NameColon: null, Expression: LiteralExpressionSyntax { Token.Value: int expected } }])
        {
            count = expected;
        }
        return count is not null;
    }

    int? PositionOf(ElementAccessExpressionSyntax access) => IsAppends(access.Expression) &&
        access.ArgumentList.Arguments is [{ NameColon: null, Expression: LiteralExpressionSyntax { Token.Value: int index } }] ? index : null;

    bool IsAppends(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "AppendedEvents", Expression: var receiver } && IsScenario(receiver) &&
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol property &&
        (property.ContainingType.Is(Chronicle) || property.ContainingType.ContainingType.Is(Chronicle));
}
