// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable MA0136 // Raw String contains an implicit end of line character; the text is compared token by token

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// Renders the reactor Stage emits for a projection that targets a public event.
/// </summary>
/// <remarks>
/// Mirrors <c>SemanticPublicationArtifactRenderer</c> of Cratis/Stage at origin/main d4f1b134 (Source/Rendering.Cratis/Semantics),
/// with every name fully qualified: the comparison with a reactor goes through <see cref="Captures.QualifiedTokens"/>,
/// so whichever imports shorten the names of the reactor, it is only the same reactor when they bind to the same types.
/// </remarks>
public static class PublicationTemplate
{
    const string Comparison = """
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
        """;

    /// <summary>
    /// Renders the reactor of a publication.
    /// </summary>
    /// <param name="shape">The <see cref="PublicationShape"/> to render.</param>
    /// <returns>The source of the reactor type, without its namespace.</returns>
    public static string Render(PublicationShape shape)
    {
        var handlers = string.Join('\n', shape.Handlers.Select(handler => Handler(shape, handler)));

        return $$"""
            [global::Cratis.Chronicle.Reactors.ReactorAttribute({{Literal(shape.Identity)}})]
            public class {{shape.TypeName}}(global::Cratis.Chronicle.IEventStore eventStore) : global::Cratis.Chronicle.Reactors.IReactor
            {
                {{handlers}}

                sealed class PublicationAppendFailed() : global::System.Exception("The public event could not be appended to the outbox.");

                {{Comparison}}
            }
            """;
    }

    static string Handler(PublicationShape shape, PublicationHandler handler)
    {
        var tags = shape.Tags.Select(Literal).ToArray();
        var arguments = string.Join(", ", handler.Arguments.Select(Argument));

        return $$"""
            public async global::System.Threading.Tasks.Task {{handler.Name}}({{handler.SourceType}} @event, global::Cratis.Chronicle.Events.EventContext context)
            {
                var outbox = eventStore.GetEventSequence(global::Cratis.Chronicle.EventSequences.EventSequenceId.Outbox);
                var history = await outbox.GetForEventSourceIdAndEventTypes(context.EventSourceId, filterEventTypes: [eventStore.EventTypes.GetEventTypeFor(typeof({{shape.TargetType}}))]);
                var previous = history.OrderBy(fact => fact.Context.SequenceNumber.Value).LastOrDefault()?.Content as {{shape.TargetType}};
                var published = new {{shape.TargetType}}({{arguments}});
                if (previous is null || !SamePublicValue(previous, published))
                {
                    var result = await outbox.Append(context.EventSourceId, published{{(tags.Length == 0 ? string.Empty : $", tags: [{string.Join(", ", tags)}]")}});
                    if (!result.IsSuccess)
                    {
                        throw new PublicationAppendFailed();
                    }
                }
            }
            """;
    }

    static string Argument(PublicationArgument argument) => argument.Kind switch
    {
        PublicationValueKind.EventProperty => $"@event.{argument.Text}",
        PublicationValueKind.Text => argument.Concept is { } concept ? $"new {concept}({Literal(argument.Text)})" : Literal(argument.Text),
        _ => $"previous?.{argument.Property}"
    };

    static string Literal(string value) => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
