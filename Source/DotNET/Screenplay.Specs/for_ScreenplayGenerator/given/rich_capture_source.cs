// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>
/// The source of a capture over two foreign events with guarded appends, as Stage renders the PublicEvents
/// CapturesFromEventsV9 <c>Receive</c> slice.
/// </summary>
/// <remarks>
/// The reactor reproduces the <c>Feed</c> reactor of the Stage dump <c>Stage-dump-PublicEvents-CapturesFromEventsV9.txt</c>
/// as rendered by <c>SemanticCaptureArtifactRenderer</c> at Stage origin/main d4f1b134 (one handler per source, one
/// guarded append per <c>append</c>, the guards of <c>SemanticCaptureStateRendering.Condition</c>, a plain
/// string key). The state members are the ones of <see cref="typed_capture_source"/>. The text is embedded so no
/// specification depends on a path outside this repository.
/// </remarks>
public static class rich_capture_source
{
    /// <summary>The path of the capture slice.</summary>
    public const string ReceivePath = "Library/Sales/Orders/ReceiveOrders/";

    const string Identity = "sem1:1250713e62d06a8ea1817e00cb5a5eff355e04c071301489b64f733f5189fb71";

    /// <summary>
    /// Builds the files of the reduced application with the capture reactor fully qualified.
    /// </summary>
    /// <param name="mutate">Optionally changes the reactor text, to prove a near miss is refused.</param>
    /// <returns>The source files.</returns>
    public static (string Path, string Text)[] Files(Func<string, string>? mutate = null) =>
        Compose((mutate ?? (text => text))(Reactor()));

    /// <summary>
    /// Builds the files of the reduced application with the capture reactor in Stage's shortened form.
    /// </summary>
    /// <param name="mutate">Optionally changes the reactor text, to prove a near miss is refused.</param>
    /// <returns>The source files.</returns>
    public static (string Path, string Text)[] ShortenedFiles(Func<string, string>? mutate = null) =>
        Compose(stage_shortened_capture_source.Shorten((mutate ?? (text => text))(Reactor())));

    /// <summary>
    /// Gets the text of the capture reactor, fully qualified.
    /// </summary>
    /// <returns>The reactor source.</returns>
    public static string Reactor()
    {
        var members = typed_capture_source.Reactor(false);
        members = members[members.IndexOf("static global::System.Collections.Generic.Dictionary<string, object?> Overlay(", StringComparison.Ordinal)..]
            .Replace("OrderIntake", "Feed", StringComparison.Ordinal)
            .Replace("'orderId'", "'id'", StringComparison.Ordinal);

        return $$"""
            using System.Collections.Generic;
            using System.Linq;

            namespace Library.Sales.Orders.ReceiveOrders;

            [global::Cratis.Chronicle.Events.EventStoreAttribute("carrier")]
            [global::Cratis.Chronicle.Reactors.ReactorAttribute("{{Identity}}")]
            [global::Cratis.Chronicle.Reactors.OnceOnlyAttribute]
            public class Feed(global::Cratis.Chronicle.IEventStore eventStore) : global::Cratis.Chronicle.Reactors.IReactor
            {
                {{Handler("OnArrived", "Arrived")}}

                {{Handler("OnLabelled", "Labelled")}}

                async global::System.Threading.Tasks.Task<global::System.Collections.Generic.Dictionary<string, object?>?> Previous(global::System.Collections.Generic.Dictionary<string, object?> observed, global::Cratis.Chronicle.Events.EventContext context)
                {
                    var key = observed.GetValueOrDefault("id");
                    if (key is null || (ConceptValue(key) ?? key) is string text && string.IsNullOrWhiteSpace(text)) throw new EmptyCaptureKey();
                    var inbox = eventStore.GetEventSequence(global::Cratis.Chronicle.Reactors.ReactorTypeExtensions.GetEventSequenceId(typeof(Feed)));
                    var history = await inbox.GetFromSequenceNumber(global::Cratis.Chronicle.Events.EventSequenceNumber.First, filterEventTypes: [eventStore.EventTypes.GetEventTypeFor(typeof(global::Library.Sales.Orders.ReceiveOrders.Arrived)), eventStore.EventTypes.GetEventTypeFor(typeof(global::Library.Sales.Orders.ReceiveOrders.Labelled))]);
                    global::System.Collections.Generic.Dictionary<string, object?>? previous = null;
                    foreach (var fact in history.Where(fact => fact.Context.SequenceNumber.Value < context.SequenceNumber.Value).OrderBy(fact => fact.Context.SequenceNumber.Value))
                    {
                        if (Observe(fact.Content) is { } fields && Same(fields.GetValueOrDefault("id"), key)) previous = Overlay(previous, fields);
                    }
                    return previous;
                }

                static global::System.Collections.Generic.Dictionary<string, object?>? Observe(object content) => content switch
                {
                    global::Library.Sales.Orders.ReceiveOrders.Arrived @event => new() { ["id"] = @event.Id, ["status"] = @event.Status },
                    global::Library.Sales.Orders.ReceiveOrders.Labelled @event => new() { ["id"] = @event.Id, ["label"] = @event.Label },
                    _ => null
                };

                {{members}}
            """;
    }

    static string Handler(string name, string source) => $$"""
        // Each effect is keyed by its delivery; a kernel without idempotent appends refuses the key rather than appending twice.
        public async global::System.Threading.Tasks.Task<global::System.Collections.Generic.IEnumerable<object>> {{name}}(global::Library.Sales.Orders.ReceiveOrders.{{source}} @event, global::Cratis.Chronicle.Events.EventContext context, global::Cratis.Chronicle.Reactors.ReactorDelivery delivery)
        {
            var effects = new global::System.Collections.Generic.List<object>();
            var observed = Observe(@event)!;
            var previous = await Previous(observed, context);
            var current = Overlay(previous, observed);
            if (previous is not null && SameState(previous, current)) return effects;
            if (previous is null)
            {
                effects.Add(new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(@event.Id, new global::Library.Sales.Orders.ReceiveOrders.Added()) { IdempotencyKey = delivery.IdempotencyKeyFor("{{Identity}}/0") });
            }
            if (previous is not null && Text(previous.GetValueOrDefault("status")) == "sent" && Text(current.GetValueOrDefault("status")) == "delivered")
            {
                effects.Add(new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(@event.Id, new global::Library.Sales.Orders.ReceiveOrders.StatusRecorded(Field<string>(current, "id", required: true), Field<string>(current, "status", required: true))) { IdempotencyKey = delivery.IdempotencyKeyFor("{{Identity}}/1") });
            }
            if (previous is not null && (Changed(previous, current, "label")))
            {
                effects.Add(new global::Cratis.Chronicle.EventSequences.EventForEventSourceId(@event.Id, new global::Library.Sales.Orders.ReceiveOrders.LabelRecorded(Field<string>(current, "id", required: true), Field<string>(current, "status", required: true), Field<string>(current, "label", required: true))) { IdempotencyKey = delivery.IdempotencyKeyFor("{{Identity}}/2") });
            }
            return effects;
        }
        """;

    static (string Path, string Text)[] Compose(string reactor) =>
    [
        (ReceivePath + "Arrived.cs", Event("Arrived", "string Id, string Status", "carrier")),
        (ReceivePath + "Labelled.cs", Event("Labelled", "string Id, string Label", "carrier")),
        (ReceivePath + "Added.cs", Event("Added", string.Empty, null)),
        (ReceivePath + "StatusRecorded.cs", Event("StatusRecorded", "string Id, string Status", null)),
        (ReceivePath + "LabelRecorded.cs", Event("LabelRecorded", "string Id, string Status, string Label", null)),
        (ReceivePath + "Feed.cs", reactor)
    ];

    static string Event(string name, string parameters, string? origin) => $$"""
        namespace Library.Sales.Orders.ReceiveOrders;

        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        {{(origin is null ? string.Empty : $"[global::Cratis.Chronicle.Events.EventStoreAttribute(\"{origin}\")]")}}
        public record {{name}}({{parameters}});
        """;
}
