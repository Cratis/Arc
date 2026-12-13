// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Constraints;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Reactors;

/// <summary>
/// Reads the reactor handlers whose whole effect can be stated as a declarative reaction.
/// </summary>
/// <param name="models">The <see cref="SemanticModels"/> every handler is read through.</param>
/// <remarks>
/// A reaction states what a reactor sets off, and the reference evaluator runs it. That is only worth saying when it
/// is exactly what the reactor does at run time, so the shapes recognized here are the ones Chronicle and Arc give a
/// fixed meaning to:
/// <list type="bullet">
///   <item>An event returned by a synchronous handler declared to return that event, or a collection of events
///   returned as a sequence of events or of <see langword="object"/>, is appended to the event source of the triggering
///   event - what <c>produces</c> says when it names no destination.</item>
///   <item>A collection of commands returned as a sequence of <see langword="object"/>, or a command or collection of
///   commands returned through a <see cref="System.Threading.Tasks.Task{TResult}"/>, is executed through the command
///   pipeline with no caller, in order, stopping at the first that fails - what <c>invokes</c> says.</item>
/// </list>
/// The handler takes nothing but the event and its context. Its effects must be handed back directly or through a
/// proven accumulator, and each value has to be a property of the triggering event, the time it occurred, or a
/// constant. Anything else is code, and the reaction keeps pointing at its file.
/// <para>
/// Observation and returned-command identity are recovered separately from the body. Tag and non-event-log
/// observation still prevent declarative recovery. A two-argument <c>EventForEventSourceId</c> wrapper preserves its
/// explicit destination; extra routing metadata and identity providers remain code.
/// </para>
/// </remarks>
public class ReactionReader(SemanticModels models)
{
    /// <summary>
    /// The property of the event context a reaction can read as <c>$context.occurred</c>.
    /// </summary>
    public const string OccurredProperty = "Occurred";

    /// <summary>
    /// The context path the occurrence time is read through.
    /// </summary>
    public const string OccurredContext = "occurred";

    const string TaskType = "System.Threading.Tasks.Task`1";
    const string FromResultMethod = "FromResult";

    /// <summary>
    /// Gets coverage used to prove returned event batches equivalent to sequential appends.
    /// </summary>
    internal ConstraintCoverage? Constraints { get; init; }

    /// <summary>
    /// Reads the declarative reactions of a reactor.
    /// </summary>
    /// <param name="reactor">The type declaring the reactor.</param>
    /// <param name="handlers">The handlers of the reactor.</param>
    /// <returns>The reactions, one per observed event whose handler can be stated.</returns>
    public IEnumerable<ReactionModel> Read(INamedTypeSymbol reactor, IReadOnlyList<IMethodSymbol> handlers) =>
        Read(reactor, handlers, ReactorMetadataReader.RoutesAppends(reactor, handlers, models));

    /// <summary>
    /// Gets the single expression a body returns.
    /// </summary>
    /// <param name="body">The body of the handler.</param>
    /// <param name="model">The semantic model proving local accumulator uses.</param>
    /// <returns>The expression, or <see langword="null"/> when the body does anything else.</returns>
    internal static ExpressionSyntax? ReturnedBy(SyntaxNode body, SemanticModel model) => body switch
    {
        ExpressionSyntax expression => expression,
        BlockSyntax { Statements: [ReturnStatementSyntax { Expression: { } expression }] } => expression,
        BlockSyntax block when block.Statements.LastOrDefault() is ReturnStatementSyntax { Expression: { } expression } && ReturnedAccumulator.Read(expression, model) is not null => expression,
        BlockSyntax block when HasReactionPrologue(block, model) => ((ReturnStatementSyntax)block.Statements[^1]).Expression,
        _ => null
    };

    /// <summary>
    /// Gets the items of a literal collection.
    /// </summary>
    /// <param name="expression">The expression to read.</param>
    /// <returns>The items, or <see langword="null"/> when the expression is not a literal collection.</returns>
    internal static IReadOnlyList<ExpressionSyntax>? ItemsOf(ExpressionSyntax expression) => Unparenthesize(expression) switch
    {
        CollectionExpressionSyntax collection when collection.Elements.All(_ => _ is ExpressionElementSyntax) =>
            [.. collection.Elements.OfType<ExpressionElementSyntax>().Select(_ => _.Expression)],
        ArrayCreationExpressionSyntax { Initializer: { } initializer } => [.. initializer.Expressions],
        ImplicitArrayCreationExpressionSyntax { Initializer: { } initializer } => [.. initializer.Expressions],
        _ => null
    };

    /// <summary>
    /// Gets literal collection items or the proven additions to a returned local list.
    /// </summary>
    /// <param name="expression">The returned collection.</param>
    /// <param name="model">The semantic model resolving list uses.</param>
    /// <returns>The original item expressions, or null when they cannot be proved.</returns>
    internal static IReadOnlyList<ExpressionSyntax>? ItemsOf(ExpressionSyntax expression, SemanticModel model) =>
        ItemsOf(expression) ?? ReturnedAccumulator.Read(expression, model);

    /// <summary>
    /// Gets the value a handler hands back, looking through a completed task.
    /// </summary>
    /// <param name="handler">The handler.</param>
    /// <param name="returned">The expression the body returns.</param>
    /// <param name="semanticModel">The model the body is read through.</param>
    /// <param name="result">The type of the value handed back.</param>
    /// <param name="asynchronous">Whether the value is handed back through a task.</param>
    /// <returns>The expression of the value, or <see langword="null"/> when it is not handed back directly.</returns>
    internal static ExpressionSyntax? ValueOf(
        IMethodSymbol handler,
        ExpressionSyntax returned,
        SemanticModel semanticModel,
        out ITypeSymbol? result,
        out bool asynchronous)
    {
        result = handler.ReturnType;
        asynchronous = false;
        if (handler.ReturnType is not INamedTypeSymbol { TypeArguments: [var awaited] } task ||
            task.OriginalDefinition.FullMetadataName() != TaskType)
        {
            return returned;
        }

        result = awaited;
        asynchronous = true;
        if (handler.IsAsync)
        {
            return returned;
        }

        return Unparenthesize(returned) is InvocationExpressionSyntax { ArgumentList.Arguments: [var argument] } invocation &&
            semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: true } method &&
            string.Equals(method.Name, FromResultMethod, StringComparison.Ordinal) &&
            method.ContainingType.FullMetadataName() == "System.Threading.Tasks.Task"
                ? argument.Expression
                : null;
    }

    /// <summary>
    /// Reads the declarative reactions with the reactor's append routing already classified.
    /// </summary>
    /// <param name="reactor">The type declaring the reactor.</param>
    /// <param name="handlers">The handlers of the reactor.</param>
    /// <param name="routesAppends">Whether returned events use an unsupported context append route.</param>
    /// <returns>The declarative reactions.</returns>
    internal IEnumerable<ReactionModel> Read(INamedTypeSymbol reactor, IReadOnlyList<IMethodSymbol> handlers, bool routesAppends)
    {
        if (IsNarrowed(reactor, handlers))
        {
            return [];
        }

        return handlers
            .GroupBy(_ => _.Parameters[0].Type, SymbolEqualityComparer.Default)
            .Where(_ => _.Count() == 1)
            .Select(_ => Read(_.Single(), routesAppends))
            .OfType<ReactionModel>()
            .ToList();
    }

    /// <summary>
    /// Determines whether Chronicle narrows occurrences by tags or a non-event-log sequence.
    /// </summary>
    /// <param name="reactor">The type declaring the reactor.</param>
    /// <param name="handlers">The handlers of the reactor.</param>
    /// <returns>True when the remaining observation semantics cannot be stated.</returns>
    /// <remarks>
    /// Tags and inbox or other sequence observation remain opaque. Source and stream filters are handled separately
    /// by metadata admission, and raw append routes are checked only for handlers returning events. Inherited
    /// sequence and tag declarations still require asking the bases.
    /// </remarks>
    static bool IsNarrowed(INamedTypeSymbol reactor, IReadOnlyList<IMethodSymbol> handlers)
    {
        for (var current = reactor; current is not null; current = current.BaseType)
        {
            foreach (var attribute in current.GetAttributes())
            {
                if (attribute.AttributeClass is not { } type)
                {
                    continue;
                }

                if (type.Is(WellKnownTypeNames.FilterEventsByTagAttribute) ||
                    type.Is(WellKnownTypeNames.EventStoreAttribute))
                {
                    return true;
                }

                if (NamesASequence(type) && !NamesTheEventLog(type, attribute))
                {
                    return true;
                }
            }
        }

        return handlers.Any(handler =>
            handler.Parameters[0].Type.HasAttribute(WellKnownTypeNames.EventStoreAttribute) ||
            handler.Parameters[0].Type.ContainingAssembly?.HasAttribute(WellKnownTypeNames.EventStoreAttribute) == true);
    }

    /// <summary>
    /// Determines whether an attribute names the sequence a reactor observes.
    /// </summary>
    /// <param name="type">The type of the attribute.</param>
    /// <returns>True when it is or derives from <c>[EventSequence]</c>.</returns>
    static bool NamesASequence(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Is(WellKnownTypeNames.EventSequenceAttribute))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a sequence attribute names the event log.
    /// </summary>
    /// <param name="type">The type of the attribute.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>True when it is <c>[EventLog]</c> or <c>[EventSequence("event-log")]</c>.</returns>
    static bool NamesTheEventLog(INamedTypeSymbol type, AttributeData attribute) =>
        type.Is(WellKnownTypeNames.EventLogAttribute) ||
        (type.Is(WellKnownTypeNames.EventSequenceAttribute) &&
            attribute.ConstructorArguments is [{ Value: string sequence }] &&
            string.Equals(sequence, ReactorReader.EventLogSequence, StringComparison.Ordinal));

    /// <summary>
    /// Strips the parentheses around an expression, and nothing else.
    /// </summary>
    /// <param name="expression">The expression to strip.</param>
    /// <returns>The expression within.</returns>
    /// <remarks>
    /// A cast is a conversion, and a value converted on its way into a property is not the value of the property it
    /// came from, so unlike a mapping of a command a cast is not looked through.
    /// </remarks>
    static ExpressionSyntax Unparenthesize(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unparenthesize(parenthesized.Expression) : expression;

    /// <summary>
    /// Gets the element type of a sequence, ignoring text.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>The element type, or <see langword="null"/> when the type is not a sequence.</returns>
    static ITypeSymbol? ElementOf(ITypeSymbol type) => EventReader.IsEvent(type) ? null : CollectionElements.ElementOf(type);

    /// <summary>
    /// Determines whether a returned value is one Chronicle hands to a side effect handler as it is.
    /// </summary>
    /// <param name="result">The type the handler hands back.</param>
    /// <param name="asynchronous">Whether it is handed back through a task.</param>
    /// <param name="created">The types the handler constructs.</param>
    /// <param name="sequence">Whether the value is a sequence.</param>
    /// <returns>True when the handler is a handler Chronicle registers and the value has one fixed meaning.</returns>
    /// <remarks>
    /// Chronicle registers a synchronous handler only when it returns an event type or a sequence of events or of
    /// objects; a synchronous handler returning a command is rejected. Whatever a task completes with is handed to the
    /// side effect handlers. Mixed results have runtime support, but their complete routing envelope is not read
    /// here, so only a homogeneous literal result is recovered.
    /// </remarks>
    static bool IsHandedOver(ITypeSymbol result, bool asynchronous, IReadOnlyList<INamedTypeSymbol> created, bool sequence)
    {
        var events = created.All(IsEventEffect);
        var commands = created.All(CommandReader.IsCommand);
        if (!events && !commands)
        {
            return false;
        }

        if (asynchronous)
        {
            return true;
        }

        if (!sequence)
        {
            return events && SymbolEqualityComparer.Default.Equals(result, created[0]);
        }

        return IsHandedOverSequence(result, events);
    }

    static bool IsEventEffect(ITypeSymbol type) => EventReader.IsEvent(type) || type.Is(EventWrapperType.MetadataName);

    static bool IsUnambiguousEvent(ITypeSymbol type) => EventReader.IsEvent(type) && !CommandReader.IsCommand(type);

    /// <summary>
    /// Keeps refusal-produced events separate from direct appends so their delivery keys do not collide.
    /// </summary>
    /// <param name="events">The direct appends.</param>
    /// <param name="commands">The returned invocations.</param>
    /// <param name="routesAppends">Whether bare appends inherit unsupported routing.</param>
    /// <returns>Whether the batch has representable routing and delivery keys.</returns>
    static bool CanReadConditionalBatch(List<ReactionEffect> events, List<InvocationModel> commands, bool routesAppends) =>
        events.Count == 0 || (!HasUnsupportedRouting(events, routesAppends) && !commands.Exists(ProducesOnRefusal));

    static bool HasUnsupportedRouting(List<ReactionEffect> events, bool routesAppends) => routesAppends && events.Exists(InheritsContextRoute);

    static bool ProducesOnRefusal(InvocationModel command) => command.OnRefused.Any(branch => branch.Produces.Count > 0);

    static bool HasReactionPrologue(BlockSyntax block, SemanticModel model)
    {
        if (block.Statements.Count < 2 || block.Statements[^1] is not ReturnStatementSyntax { Expression: not null })
        {
            return false;
        }
        var prologue = block.Statements.Take(block.Statements.Count - 1).ToList();

        return prologue.TrueForAll(statement => ReactionLocalAliases.IsAliasDeclaration(statement, model)) ||
            (prologue.Count(ReactionGuards.IsGuard) == 1 && prologue.TrueForAll(statement => ReactionGuards.IsGuard(statement) || ReactionLocalAliases.IsAliasDeclaration(statement, model)));
    }

    static bool IsHandedOverSequence(ITypeSymbol result, bool events)
    {
        var element = ElementOf(result);

        return element?.SpecialType == SpecialType.System_Object || (events && element is not null && IsEventEffect(element));
    }

    static bool IsSupportedHandler(IMethodSymbol handler) => !handler.IsGenericMethod && !handler.ReturnsVoid &&
        !handler.HasAttribute(WellKnownTypeNames.ReplayAttribute) && handler.Parameters.Length <= 2 &&
        handler.Parameters.Skip(1).All(parameter => parameter.Type.Is(WellKnownTypeNames.EventContext));

    static List<ReactionEffect>? ReadEffects(ExpressionSyntax value, SemanticModel model, IMethodSymbol handler, bool sequence)
    {
        var items = sequence ? ItemsOf(value, model) : [value];
        if (items is null || items.Count == 0)
        {
            return null;
        }
        var effects = items.Select(item => ReactionEffects.Read(item, model, handler)).ToList();

        return effects.Exists(effect => effect is null) ? null : effects.OfType<ReactionEffect>().ToList();
    }

    static (ExpressionSyntax Value, ITypeSymbol Type, bool Asynchronous)? ReadValue(IMethodSymbol handler, SyntaxNode body, SemanticModel model)
    {
        if (ReturnedBy(body, model) is not { } returned)
        {
            return null;
        }
        if (ValueOf(handler, returned, model, out var result, out var asynchronous) is not { } value)
        {
            return null;
        }

        return result is null ? null : (value, result, asynchronous);
    }

    static bool InheritsContextRoute(ReactionEffect effect) => EventReader.IsEvent(effect.Type) && effect.Destination is null && !effect.IsTriggerEventSource;

    /// <summary>
    /// Reads one handler.
    /// </summary>
    /// <param name="handler">The handler to read.</param>
    /// <param name="routesAppends">Whether appended events require routing the reaction cannot state.</param>
    /// <returns>The <see cref="ReactionModel"/>, or <see langword="null"/> when the handler is code.</returns>
    ReactionModel? Read(IMethodSymbol handler, bool routesAppends)
    {
        if (!IsSupportedHandler(handler))
        {
            return null;
        }

        return HandlerBodies.Of(handler).ToList() is [var body] && models.For(body.SyntaxTree) is { } semanticModel
            ? ReadBody(handler, body, semanticModel, routesAppends) : null;
    }

    ReactionModel? ReadBody(IMethodSymbol handler, SyntaxNode body, SemanticModel semanticModel, bool routesAppends)
    {
        if (body is BlockSyntax conditional && ReturnedAccumulator.ReadConditional(conditional, semanticModel) is { } accumulator)
        {
            return ReadConditionalEffects(handler, accumulator, semanticModel, routesAppends);
        }

        var guard = body is BlockSyntax block ? block.Statements.OfType<IfStatementSyntax>().FirstOrDefault(ReactionGuards.IsGuard) : null;
        if (guard is null)
        {
            return ReadEffectsOf(handler, body, semanticModel, routesAppends);
        }

        return !handler.IsAsync && handler.ReturnType.Name is not ("Task" or "ValueTask") &&
            ReactionGuards.Read(guard, semanticModel, handler.Parameters[0]) is { } condition &&
            ReadEffectsOf(handler, body, semanticModel, routesAppends) is { } reaction
            ? reaction with { Guard = condition }
            : null;
    }

    ReactionModel? ReadConditionalEffects(
        IMethodSymbol handler,
        (ExpressionSyntax Condition, IReadOnlyList<ExpressionSyntax> Items) accumulator,
        SemanticModel model,
        bool routesAppends)
    {
        if (handler.IsAsync || ElementOf(handler.ReturnType)?.SpecialType != SpecialType.System_Object ||
            ReactionGuards.ReadConditional(accumulator.Condition, model, handler.Parameters[0]) is not { } guard)
        {
            return null;
        }

        return ReadConditionalBatch(handler, accumulator.Items, model, routesAppends) is { } reaction
            ? reaction with { Guard = guard } : null;
    }

    ReactionModel? ReadConditionalBatch(IMethodSymbol handler, IReadOnlyList<ExpressionSyntax> items, SemanticModel model, bool routesAppends)
    {
        var events = new List<ReactionEffect>();
        var commands = new List<InvocationModel>();
        var invocationReader = new ReactionInvocations(models, Constraints);
        foreach (var item in items)
        {
            var effect = ReactionEffects.Read(item, model, handler);
            if (effect is not null && IsUnambiguousEvent(effect.Type))
            {
                events.Add(effect);
                continue;
            }

            var command = effect is null ? invocationReader.ReadInvocation(item, model, handler, routesAppends) :
                ReactionInvocations.ReadAccumulatorCommand(effect, model, handler);
            if (command is null)
            {
                return null;
            }
            commands.Add(command);
        }

        return CanReadConditionalBatch(events, commands, routesAppends) && BuildReaction(handler, events, model) is { } reaction
            ? reaction with { Invokes = commands } : null;
    }

    ReactionModel? ReadEffectsOf(IMethodSymbol handler, SyntaxNode body, SemanticModel semanticModel, bool routesAppends)
    {
        if (ReadValue(handler, body, semanticModel) is not { } returned)
        {
            return null;
        }
        var sequence = ElementOf(returned.Type) is not null;
        if ((returned.Type.Is("Cratis.Arc.Chronicle.Reactors.CommandInvocation") || sequence || returned.Asynchronous) &&
            new ReactionInvocations(models, Constraints).Read(returned.Value, semanticModel, handler, routesAppends) is { } invocation)
        {
            return invocation;
        }
        if (ReadEffects(returned.Value, semanticModel, handler, sequence) is not { } effects)
        {
            return null;
        }
        if (!IsHandedOver(returned.Type, returned.Asynchronous, [.. effects.Select(effect => effect.ReturnedType)], sequence))
        {
            return null;
        }
        if (routesAppends && effects.Exists(InheritsContextRoute))
        {
            return null;
        }

        return BuildReaction(handler, effects, semanticModel);
    }

    ReactionModel? BuildReaction(IMethodSymbol handler, List<ReactionEffect> effects, SemanticModel semanticModel)
    {
        var trigger = handler.Parameters[0];
        var context = handler.Parameters.Length > 1 ? handler.Parameters[1] : null;
        var produces = new List<ProducesModel>();
        var invokes = new List<InvocationModel>();
        foreach (var effect in effects)
        {
            var creation = effect.Creation;
            var type = effect.Type;
            if (ReactionMappings.Read(creation, semanticModel, type, trigger, context) is not { } mappings)
            {
                return null;
            }

            if (EventReader.IsEvent(type))
            {
                produces.Add(new(type.Name, null, mappings) { EventTypeIdentity = EventProducers.IdentityOf(type), Destination = effect.Destination });
            }
            else
            {
                invokes.Add(new(type.Name, mappings));
            }
        }

        return new(trigger.Type.Name, produces, invokes)
        {
            UnprovenBatch = Constraints?.UnprovenBatch([.. effects.Where(_ => EventReader.IsEvent(_.Type)).Select(_ => _.Type)])
        };
    }
}
