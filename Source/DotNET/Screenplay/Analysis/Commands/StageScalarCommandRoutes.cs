// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Recovers a Stage scalar command route encoded by its sole returned event envelope.</summary>
/// <param name="models">The models binding the handler and source definition.</param>
/// <param name="types">The registry binding the declared types.</param>
internal sealed class StageScalarCommandRoutes(SemanticModels models, TypeRegistry types)
{
    static readonly string[] _explicitRouteAttributes =
    [
        WellKnownTypeNames.EventSourceTypeAttribute,
        WellKnownTypeNames.EventStreamTypeAttribute,
        WellKnownTypeNames.EventStreamIdAttribute
    ];

    /// <summary>Completes the command route when its returned event proves the declared identity and scalar key.</summary>
    /// <param name="request">The command and its already recovered productions.</param>
    /// <param name="identifier">The independently proven command identifier.</param>
    /// <param name="handler">The sole command handler.</param>
    /// <param name="fallback">The source and stream selected by the command.</param>
    /// <returns>The command route and its production, now using the command destination, if proven.</returns>
    internal (CommandRouteModel Route, ProducesModel[] Productions)? Read(
        ProducesReadRequest request, string identifier, IMethodSymbol handler, CommandRouteModel fallback)
    {
        if (request.Produces is not [var production] || SelectedDefinition(request.Command, fallback) is not { } definition)
        {
            return null;
        }

        var envelope = ReadEnvelope(handler);
        if (envelope?.Matches(request.Command, identifier, production) != true)
        {
            return null;
        }

        var route = ReadRoute(request.Command, definition, fallback, envelope);
        return route is null ? null : (route, [UsingCommandDestination(production)]);
    }

    static INamedTypeSymbol? SelectedDefinition(INamedTypeSymbol command, CommandRouteModel fallback)
    {
        if (fallback is not { Stream: not null, IdentifierType: not null, StreamIdType: null, StreamIdParts.Count: 0 } ||
            HasExplicitRoute(command) || command.FindInterface(WellKnownTypeNames.CanProvideEventSourceId) is null)
        {
            return null;
        }

        return command.GetAttribute(WellKnownTypeNames.ArcEventSourceAttributeOfT)?.AttributeClass is { TypeArguments: [INamedTypeSymbol definition] }
            ? definition : null;
    }

    static bool HasExplicitRoute(INamedTypeSymbol command) =>
        command.FindInterface(WellKnownTypeNames.CanProvideEventStreamId) is not null ||
        _explicitRouteAttributes.Any(command.HasAttribute);

    static (ExpressionSyntax? Payload, ReturnStatementSyntax? Success) ReadSuccess(IMethodSymbol handler, SyntaxNode body, SemanticModel model) => body switch
    {
        ObjectCreationExpressionSyntax expression when handler.ReturnType.Is(EventWrapperType.MetadataName) => (expression, null),
        BlockSyntax { Statements: [IfStatementSyntax, ReturnStatementSyntax { Expression: { } returned } success] }
            when IsValidationUnion(handler.ReturnType) => (StageStreamIdGuard.Payload(returned, "FromT0", model), success),
        _ => (null, null)
    };

    static bool IsValidationUnion(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeArguments: [var payload, _] } union &&
        union.Is("OneOf.OneOf`2") && payload.Is(EventWrapperType.MetadataName);

    static ExpressionSyntax? ReadStreamId(ObjectCreationExpressionSyntax payload, SemanticModel model) => payload is
        {
            ArgumentList.Arguments: [{ NameColon: null }, { NameColon: null }],
            Initializer.Expressions: [AssignmentExpressionSyntax assignment]
        } && IsStreamIdAssignment(assignment, model) ? assignment.Right : null;

    static bool IsStreamIdAssignment(AssignmentExpressionSyntax assignment, SemanticModel model) =>
        assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && assignment.Left is IdentifierNameSyntax &&
        model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol member &&
        member.ContainingType.Is(EventWrapperType.MetadataName) && string.Equals(member.Name, "EventStreamId", StringComparison.Ordinal);

    static long? CanonicalInteger(ExpressionSyntax key) => key is LiteralExpressionSyntax { Token.Value: string encoded } literal &&
        long.TryParse(encoded, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) &&
        value is >= -9007199254740991 and <= 9007199254740991 &&
        literal.Token.Text == $"\"{value.ToString(CultureInfo.InvariantCulture)}\"" ? value : null;

    static Envelope? BindEnvelope(ObjectCreationExpressionSyntax wrapper, SemanticModel model, ReturnStatementSyntax? success) =>
        ReadStreamId(wrapper, model) is { } key && ExplicitEventDestination.Read(wrapper, model) is { } destination
            ? new(destination, key, success, model) : null;

    static ProducesModel UsingCommandDestination(ProducesModel production) =>
        production with { UsesCommandContext = true, Destination = null, Route = null, CanInline = false };

    Envelope? ReadEnvelope(IMethodSymbol handler)
    {
        var body = HandlerBodies.Of(handler).SingleOrDefault();
        if (handler.Parameters.Length != 0 || body is null || models.For(body.SyntaxTree) is not { } model)
        {
            return null;
        }

        var (payload, success) = ReadSuccess(handler, body, model);
        return payload is ObjectCreationExpressionSyntax wrapper ? BindEnvelope(wrapper, model, success) : null;
    }

    CommandRouteModel? ReadRoute(INamedTypeSymbol command, INamedTypeSymbol definition, CommandRouteModel fallback, Envelope envelope)
    {
        var declared = DeclaredStream(definition, fallback, envelope.Model);
        return declared is null ? null : CompleteRoute(declared, definition, command, envelope);
    }

    CommandRouteModel? DeclaredStream(INamedTypeSymbol definition, CommandRouteModel fallback, SemanticModel model)
    {
        var source = StageEventSourceDeclarations.ReadDefinition(definition, model.Compilation, models, types);
        return source is not null && source.IdentifierType == fallback.IdentifierType &&
            source.Streams.Where(stream => stream.Identity == fallback.Identity && stream.StreamIdType is not null).ToList() is [var stream]
            ? stream with { IdentifierType = fallback.IdentifierType } : null;
    }

    CommandRouteModel? CompleteRoute(CommandRouteModel declared, INamedTypeSymbol definition, INamedTypeSymbol command, Envelope envelope) =>
        envelope.Success is not null ? ReadCheckedText(declared, definition, command, envelope) : ReadIntegerLiteral(declared, envelope.Key);

    CommandRouteModel? ReadCheckedText(CommandRouteModel declared, INamedTypeSymbol definition, INamedTypeSymbol command, Envelope envelope)
    {
        var input = new StageScalarStreamIds(envelope.Model, command, envelope.Success).ReadKey(envelope.Key, definition);
        return input is { Type.SpecialType: SpecialType.System_String } && types.Resolve(input.Type) == declared.StreamIdType
            ? declared with { StreamId = input.Name } : null;
    }

    CommandRouteModel? ReadIntegerLiteral(CommandRouteModel declared, ExpressionSyntax key) =>
        CanonicalInteger(key) is { } number &&
        types.Concepts.Any(concept => concept.Name == declared.StreamIdType!.Name && concept.Primitive == ScreenplayPrimitive.Int)
            ? declared with { StreamIdLiteral = new(number) } : null;

    sealed record Envelope(ExplicitEventDestination Destination, ExpressionSyntax Key, ReturnStatementSyntax? Success, SemanticModel Model)
    {
        internal bool Matches(INamedTypeSymbol command, string identifier, ProducesModel production) =>
            production.EventTypeIdentity == EventProducers.IdentityOf(Destination.EventType) &&
            production is { When: null, UnavailableCondition: null, UnavailableDestination: null } &&
            Destination.Destination is IdentifierNameSyntax && ProductionValues.Path(Destination.Destination, Model, command, null) == identifier;
    }
}
