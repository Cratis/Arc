// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Inverts Stage's checked routes only when every returned envelope and every early exit is accounted for.</summary>
/// <param name="models">The models binding the source definitions.</param>
/// <param name="types">The registry binding the declared types.</param>
internal sealed class StageCheckedProductionRoutes(SemanticModels models, TypeRegistry types)
{
    readonly SemanticModels _models = models;
    readonly TypeRegistry _types = types;

    /// <summary>Reads the command default and its ordered productions as a single proof.</summary>
    /// <param name="request">The command and already recovered event shapes and conditions.</param>
    /// <param name="identifier">The independently proven command identifier property.</param>
    /// <param name="handler">The sole command handler.</param>
    /// <param name="fallback">The source and stream selected by the command attribute.</param>
    /// <returns>The recovered command and production routes, or null if the plan is unproven.</returns>
    internal (CommandRouteModel Route, ProducesModel[] Productions)? Read(
        ProducesReadRequest request, string identifier, IMethodSymbol handler, CommandRouteModel fallback)
    {
        var command = request.Command;
        if (SelectedDefinition(command, fallback) is not { } definition || ReadSuccess(handler) is not { } shape)
        {
            return null;
        }

        var (body, success, payload, model) = shape;
        var envelopes = ReadShape(body, payload, model, command);
        if (envelopes is not { PrefixLength: > 0 } effects || effects.Events.Length != request.Produces.Count)
        {
            return null;
        }

        var declared = DeclaredStream(definition, fallback.Identity, model);
        if (declared is null)
        {
            return null;
        }
        if (effects.Events.Length == 1 && !IsSingleComposite(command, declared, fallback))
        {
            return null;
        }

        return new HandlerRoutes(command, identifier, success, model, this)
            .Read(effects.Events.Zip(request.Produces), definition, declared, body.Statements.Take(effects.PrefixLength));
    }

    static bool HasKey(CommandRouteModel stream) => stream.StreamIdType is not null || stream.StreamIdParts.Count > 0;

    static INamedTypeSymbol? SelectedDefinition(INamedTypeSymbol command, CommandRouteModel fallback) =>
        !HasKey(fallback) && !command.HasAttribute(WellKnownTypeNames.EventStreamIdAttribute) &&
        command.FindInterface(WellKnownTypeNames.CanProvideEventStreamId) is null
            ? command.GetAttribute(WellKnownTypeNames.ArcEventSourceAttributeOfT)?.AttributeClass?.TypeArguments.SingleOrDefault() as INamedTypeSymbol
            : null;

    static bool IsSingleComposite(INamedTypeSymbol command, CommandRouteModel declared, CommandRouteModel fallback) =>
        declared is { StreamIdParts.Count: > 0, IdentifierType: not null } && declared.IdentifierType == fallback.IdentifierType &&
        command.FindInterface(WellKnownTypeNames.CanProvideEventSourceId) is not null &&
        !command.HasAttribute(WellKnownTypeNames.EventSourceTypeAttribute) && !command.HasAttribute(WellKnownTypeNames.EventStreamTypeAttribute);

    static bool IsEventSequence(ITypeSymbol? type) => type is INamedTypeSymbol sequence &&
        sequence.Is("System.Collections.Generic.IEnumerable`1") && sequence.TypeArguments[0].Is(EventWrapperType.MetadataName);

    static (ExplicitEventDestination[] Events, int PrefixLength)? ReadShape(BlockSyntax body, ExpressionSyntax payload, SemanticModel model, INamedTypeSymbol command)
    {
        var type = model.GetTypeInfo(payload).ConvertedType;
        if (type.Is(EventWrapperType.MetadataName))
        {
            return ReadSingleEnvelope(payload, model) is { } single ? ([single], body.Statements.Count - 1) : null;
        }
        return IsEventSequence(type) ? ReadSequence(body, payload, model, command) : null;
    }

    static ExplicitEventDestination? ReadSingleEnvelope(ExpressionSyntax payload, SemanticModel model) => payload is ObjectCreationExpressionSyntax
    {
        ArgumentList.Arguments: [{ NameColon: null, Expression: IdentifierNameSyntax }, { NameColon: null, Expression: ObjectCreationExpressionSyntax }],
        Initializer.Expressions.Count: 1
    } wrapper ? ExplicitEventDestination.Read(wrapper, model) : null;

    static (ExplicitEventDestination[] Events, int PrefixLength)? ReadSequence(BlockSyntax body, ExpressionSyntax payload, SemanticModel model, INamedTypeSymbol command)
    {
        if (payload is not ArrayCreationExpressionSyntax array)
        {
            return new StageUnconditionalAppend(body, model).ReadCheckedList(command);
        }
        return ReadArray(array, model) is { } items ? (items, body.Statements.Count - 1) : null;
    }

    static ExplicitEventDestination[]? ReadArray(ArrayCreationExpressionSyntax array, SemanticModel model)
    {
        if (array.Initializer?.Expressions is not { Count: >= 2 } elements || !IsEnvelopeArray(model.GetTypeInfo(array).Type))
        {
            return null;
        }
        var items = elements.OfType<BaseObjectCreationExpressionSyntax>().Select(item => ExplicitEventDestination.Read(item, model)).OfType<ExplicitEventDestination>().ToArray();
        return items.Length == elements.Count ? items : null;
    }

    static bool IsEnvelopeArray(ITypeSymbol? type) => type is IArrayTypeSymbol { Rank: 1 } array && array.ElementType.Is(EventWrapperType.MetadataName);

    static BlockSyntax? HandlerBody(IMethodSymbol handler) => handler.Parameters.Length == 0 &&
        HandlerBodies.Of(handler).SingleOrDefault() is BlockSyntax { Parent: MethodDeclarationSyntax } body ? body : null;

    (BlockSyntax Body, ReturnStatementSyntax Success, ExpressionSyntax Payload, SemanticModel Model)? ReadSuccess(IMethodSymbol handler)
    {
        var body = HandlerBody(handler);
        if (body is null || _models.For(body.SyntaxTree) is not { } model)
        {
            return null;
        }
        return body.Statements.LastOrDefault() is ReturnStatementSyntax { Expression: { } returned } success &&
            StageStreamIdGuard.Payload(returned, "FromT0", model) is { } payload ? (body, success, payload, model) : null;
    }

    CommandRouteModel? DeclaredStream(INamedTypeSymbol definition, RouteIdentity identity, SemanticModel model)
    {
        var source = StageEventSourceDeclarations.ReadDefinition(definition, model.Compilation, _models, _types);
        var streams = source?.Streams.Where(stream => stream.Identity == identity).ToArray();
        return streams is [var stream] ? stream with { IdentifierType = source!.IdentifierType } : null;
    }

    sealed class HandlerRoutes(
        INamedTypeSymbol command,
        string identifier,
        ReturnStatementSyntax success,
        SemanticModel model,
        StageCheckedProductionRoutes reader)
    {
        readonly StageScalarStreamIds _scalar = new(model, command, success);
        readonly List<IfStatementSyntax> _overrides = [];
        IfStatementSyntax[]? _defaultChecks;
        CommandRouteModel? _defaultRoute;

        internal (CommandRouteModel Route, ProducesModel[] Productions)? Read(
            IEnumerable<(ExplicitEventDestination Envelope, ProducesModel Production)> effects,
            INamedTypeSymbol definition,
            CommandRouteModel declared,
            IEnumerable<StatementSyntax> prefix)
        {
            var recovered = new List<ProducesModel>();
            foreach (var (envelope, production) in effects)
            {
                if (ReadProduction(envelope, production, definition, declared) is not { } effect)
                {
                    return null;
                }
                recovered.Add(effect);
            }

            return _defaultRoute is not null && HasExpectedRoutes(recovered) && ChecksMatch(prefix)
                ? (_defaultRoute, [.. recovered]) : null;
        }

        static bool HasExpectedRoutes(List<ProducesModel> recovered) =>
            recovered.Count == 1 || recovered.Exists(production => production.Route is not null);

        static bool CanOverride(CommandRouteModel fallback, CommandRouteModel stream) => !HasKey(fallback) || HasKey(stream);

        ProducesModel? ReadProduction(ExplicitEventDestination envelope, ProducesModel production, INamedTypeSymbol definition, CommandRouteModel fallback)
        {
            if (!MatchesProduction(envelope, production))
            {
                return null;
            }
            var members = envelope.Wrapper.Initializer?.Expressions.ToArray() ?? [];
            if (members.Length <= 1)
            {
                return ReadDefault(members, definition, fallback) ? BindProduction(production, null) : null;
            }
            return ReadOverride(members, fallback) is { } route ? BindProduction(production, route) : null;
        }

        ProducesModel BindProduction(ProducesModel production, CommandRouteModel? route) => production with
        {
            UsesCommandContext = route is null,
            Destination = route is null ? null : new PropertyPathSource(identifier),
            Route = route,
            CanInline = false
        };

        bool MatchesProduction(ExplicitEventDestination envelope, ProducesModel production) =>
            production.EventTypeIdentity == EventProducers.IdentityOf(envelope.EventType) &&
            production is { UnavailableCondition: null, UnavailableDestination: null } &&
            ProductionValues.Path(envelope.Destination, model, command, null) == identifier;

        /// <summary>Proves Stage checks the overrides in append and part order, then the default, before selecting events.</summary>
        /// <param name="prefix">All handler statements preceding event selection and construction.</param>
        /// <returns>Whether the full list of statements matches the expected checks.</returns>
        bool ChecksMatch(IEnumerable<StatementSyntax> prefix) =>
            prefix.SequenceEqual(_overrides.Concat(_defaultChecks ?? []));

        bool ReadDefault(ExpressionSyntax[] members, INamedTypeSymbol definition, CommandRouteModel declared)
        {
            var checks = new List<IfStatementSyntax>();
            var route = ReadEnvelopeKey(members, definition, declared, checks);
            if (route is null || !MatchesDefault(route, checks))
            {
                return false;
            }
            _defaultChecks ??= [.. checks];
            _defaultRoute = route;
            return true;
        }

        bool MatchesDefault(CommandRouteModel route, List<IfStatementSyntax> checks) =>
            _defaultChecks?.SequenceEqual(checks) != false && MatchesDefaultMapping(route);

        bool MatchesDefaultMapping(CommandRouteModel route) => _defaultRoute is null ||
            (_defaultRoute.StreamId == route.StreamId && _defaultRoute.StreamIdParts.SequenceEqual(route.StreamIdParts));

        CommandRouteModel? ReadOverride(ExpressionSyntax[] members, CommandRouteModel fallback)
        {
            if (Member(members[0], "EventSource") is not TypeOfExpressionSyntax source || model.GetTypeInfo(source.Type).Type is not INamedTypeSymbol owner)
            {
                return null;
            }
            return OverrideStream(owner, members[1]) is { } stream && CanOverride(fallback, stream)
                ? ReadEnvelopeKey(members.AsSpan(2), owner, stream, _overrides) : null;
        }

        CommandRouteModel? OverrideStream(INamedTypeSymbol owner, ExpressionSyntax member)
        {
            if (StoredStream(owner, Member(member, "EventStream")) is not { } stored || EventSourceReader.ReadStoredDefinition(owner, stored, reader._models) is not { } binding)
            {
                return null;
            }
            return reader.DeclaredStream(owner, new(binding.Source, binding.Stream, binding.StoredSource, binding.StoredStream), model);
        }

        string? StoredStream(INamedTypeSymbol owner, ExpressionSyntax? selected) => selected is MemberAccessExpressionSyntax &&
            model.GetSymbolInfo(selected).Symbol is IFieldSymbol { IsConst: true, ConstantValue: string stored } field &&
            SymbolEqualityComparer.Default.Equals(field.ContainingType, owner) ? stored : null;

        CommandRouteModel? ReadEnvelopeKey(ReadOnlySpan<ExpressionSyntax> members, INamedTypeSymbol definition, CommandRouteModel stream, List<IfStatementSyntax> checks) =>
            HasKey(stream)
                ? members is [var member] && Member(member, "EventStreamId") is { } key ? ReadKey(key, definition, stream, checks) : null
                : members.IsEmpty ? stream : null;

        CommandRouteModel? ReadKey(ExpressionSyntax key, INamedTypeSymbol definition, CommandRouteModel route, List<IfStatementSyntax> guards)
        {
            if (route.StreamIdType is { } scalar)
            {
                return ReadPart(key, definition, scalar, guards) is { } path ? route with { StreamId = path.Path } : null;
            }
            return ReadComposite(key, definition, route.StreamIdParts, guards) is { } parts ? route with { StreamIdParts = parts } : null;
        }

        List<CommandStreamIdPartModel>? ReadComposite(ExpressionSyntax key, INamedTypeSymbol definition, IReadOnlyList<CommandStreamIdPartModel> declared, List<IfStatementSyntax> guards)
        {
            if (CompositeCall(key, definition) is not { } call || call.ArgumentList.Arguments.Count != declared.Count)
            {
                return null;
            }

            var parts = new List<CommandStreamIdPartModel>();
            foreach (var (part, argument) in declared.Zip(call.ArgumentList.Arguments))
            {
                if (argument is not { NameColon: null, RefKindKeyword.RawKind: 0 } || ReadPart(argument.Expression, definition, part.Type, guards) is not { } value)
                {
                    return null;
                }
                parts.Add(part with { Value = value });
            }

            return parts;
        }

        InvocationExpressionSyntax? CompositeCall(ExpressionSyntax key, INamedTypeSymbol definition) => key is InvocationExpressionSyntax call &&
            model.GetSymbolInfo(call).Symbol is IMethodSymbol codec && codec.Name == "Composite" &&
            StageStreamIdCodecs.Matches(codec, model, command, definition.ContainingNamespace) ? call : null;

        PropertyPathSource? ReadPart(ExpressionSyntax key, INamedTypeSymbol definition, TypeReferenceModel type, List<IfStatementSyntax> guards)
        {
            if (_scalar.ReadKey(key, definition) is not { } property || reader._types.Resolve(property.Type) != type)
            {
                return null;
            }
            if (GuardFor(key) is { } guard)
            {
                guards.Add(guard);
            }

            return new(property.Name);
        }

        IfStatementSyntax? GuardFor(ExpressionSyntax key) => success.Parent?.Parent is MethodDeclarationSyntax handler &&
            StageStreamIdGuard.Find(key, handler, model, success) is { } call ? StageStreamIdGuard.GuardOf(call) : null;

        ExpressionSyntax? Member(ExpressionSyntax member, string name) => member is AssignmentExpressionSyntax assignment &&
            assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && assignment.Left is IdentifierNameSyntax &&
            model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol property && property.Name == name &&
            property.ContainingType.Is(EventWrapperType.MetadataName) ? assignment.Right : null;
    }
}
