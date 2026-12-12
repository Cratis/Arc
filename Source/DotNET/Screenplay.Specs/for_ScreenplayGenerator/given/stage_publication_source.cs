// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>
/// The reduced, Stage-shaped source of the outbound publication of a public event.
/// </summary>
/// <remarks>
/// Reproduces what Stage renders for PublicEventsCorpus.V9 (PublishOrderShipped), rendered by
/// <c>SemanticPublicationArtifactRenderer</c> of Cratis/Stage at origin/main d4f1b134, with every name qualified.
/// The text is embedded so no specification depends on a path outside this repository.
/// </remarks>
public static class stage_publication_source
{
    /// <summary>The path of the publishing slice.</summary>
    public const string PublishPath = "Library/Shipping/PublishOrderShipped/";

    /// <summary>
    /// Builds the files of the reduced application.
    /// </summary>
    /// <param name="mutate">Optionally changes the reactor text, to prove a near miss is refused.</param>
    /// <param name="status">The expression of the second argument of the public event.</param>
    /// <param name="local">Whether a local command shares the namespace of the publication.</param>
    /// <returns>The source files.</returns>
    public static (string Path, string Text)[] Files(Func<string, string>? mutate = null, string status = "new global::Library.Shipping.OrderStatus(\"packed\")", bool local = false)
    {
        var files = new List<(string Path, string Text)>
        {
            ("Library/Shipping/OrderStatus.cs", Status),
            ("Library/Shipping/PackOrder/OrderPacked.cs", Packed),
            (PublishPath + "OrderShipped.cs", Shipped),
            (PublishPath + "OrderShippedPublisher.cs", (mutate ?? (text => text))(Reactor(status)))
        };
        if (local)
        {
            files.Add((PublishPath + "OrderShippedLocal.cs", Local));
        }

        return [.. files];
    }

    /// <summary>
    /// Gets the text of the publication reactor.
    /// </summary>
    /// <param name="status">The expression of the second argument of the public event.</param>
    /// <returns>The reactor source.</returns>
    public static string Reactor(string status) =>
        $$"""
        using System.Linq;

        namespace Library.Shipping.PublishOrderShipped;

        [global::Cratis.Chronicle.Reactors.ReactorAttribute("sem1:7df51312cf89358797caec9a1c98309e6baa8141bea48ce58688bf5973282361")]
        public class OrderShippedPublisher(global::Cratis.Chronicle.IEventStore eventStore) : global::Cratis.Chronicle.Reactors.IReactor
        {
            public async global::System.Threading.Tasks.Task OnOrderPacked(global::Library.Shipping.PackOrder.OrderPacked @event, global::Cratis.Chronicle.Events.EventContext context)
            {
                var outbox = eventStore.GetEventSequence(global::Cratis.Chronicle.EventSequences.EventSequenceId.Outbox);
                var history = await outbox.GetForEventSourceIdAndEventTypes(context.EventSourceId, filterEventTypes: [eventStore.EventTypes.GetEventTypeFor(typeof(global::Library.Shipping.PublishOrderShipped.OrderShipped))]);
                var previous = history.OrderBy(fact => fact.Context.SequenceNumber.Value).LastOrDefault()?.Content as global::Library.Shipping.PublishOrderShipped.OrderShipped;
                var published = new global::Library.Shipping.PublishOrderShipped.OrderShipped(@event.Carrier, {{status}});
                if (previous is null || !SamePublicValue(previous, published))
                {
                    var result = await outbox.Append(context.EventSourceId, published);
                    if (!result.IsSuccess)
                    {
                        throw new PublicationAppendFailed();
                    }
                }
            }

            sealed class PublicationAppendFailed() : global::System.Exception("The public event could not be appended to the outbox.");

            static bool SamePublicValue(object? left, object? right)
            {
                if (global::System.Object.ReferenceEquals(left, right)) return true;
                if (left is null || right is null) return false;
                if (left is not string && left is global::System.Collections.IEnumerable leftItems && right is global::System.Collections.IEnumerable rightItems)
                {
                    var first = leftItems.Cast<object?>().ToArray();
                    var second = rightItems.Cast<object?>().ToArray();
                    return first.Length == second.Length && first.Zip(second).All(pair => SamePublicValue(pair.First, pair.Second));
                }
                if (left.GetType() != right.GetType()) return false;
                if (left is string || left.GetType().IsValueType) return left.Equals(right);
                return left.GetType().GetProperties().All(property => SamePublicValue(property.GetValue(left), property.GetValue(right)));
            }

        }
        """;

    const string Status = """
        namespace Library.Shipping;

        public record OrderStatus(string Value) : global::Cratis.Concepts.ConceptAs<string>(Value);
        """;

    const string Packed = """
        namespace Library.Shipping.PackOrder;

        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record OrderPacked(string Carrier);
        """;

    const string Shipped = """
        namespace Library.Shipping.PublishOrderShipped;

        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record OrderShipped(string Carrier, global::Library.Shipping.OrderStatus Status);
        """;

    const string Local = """
        namespace Library.Shipping.PublishOrderShipped;

        [global::Cratis.Chronicle.Events.EventTypeAttribute]
        public record OrderShippedLocally(string Carrier);
        """;
}
