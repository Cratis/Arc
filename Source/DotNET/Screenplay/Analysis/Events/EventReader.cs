// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Events;

/// <summary>
/// Reads the events a slice declares.
/// </summary>
/// <param name="properties">The <see cref="PropertyReader"/> reading the properties of each event.</param>
/// <param name="diagnostics">The <see cref="ScreenplayDiagnostics"/> anything unmappable is reported to.</param>
/// <remarks>
/// Generations, tombstones and compensations are all first class in Chronicle and have no counterpart in Screenplay
/// at all. Rather than inventing syntax for them, each is reported once for the event that declares it, so that a
/// reader of the document knows exactly what it does not say.
/// </remarks>
public class EventReader(PropertyReader properties, ScreenplayDiagnostics diagnostics)
{
    /// <summary>
    /// The name of the argument carrying the generation of an event type.
    /// </summary>
    public const string GenerationArgument = "Generation";

    /// <summary>
    /// Determines whether a type is an event.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>True when the type is an event.</returns>
    public static bool IsEvent(ITypeSymbol type) => EventTypeOf(type) is not null;

    /// <summary>
    /// Reads an event.
    /// </summary>
    /// <param name="type">The type declaring the event.</param>
    /// <param name="location">Where the event lives, for use in diagnostics.</param>
    /// <returns>The <see cref="EventModel"/>.</returns>
    public EventModel Read(INamedTypeSymbol type, string location)
    {
        ReportWhatIsLost(type, location);

        var attribute = EventTypeOf(type);
        var generation = attribute?.GetNamedArgument(GenerationArgument) ?? attribute?.GetArgument(1);
        var id = generation is null or 1u ? attribute?.GetArgument(0) as string : null;
        var documentation = Documentation.RemarksOf(type);
        if (documentation?.Split('\n').Any(line => line.TrimStart().StartsWith("```", StringComparison.Ordinal)) == true)
        {
            diagnostics.Information(
                ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart,
                $"The remarks of '{type.Name}' contain a Markdown fence that cannot be nested in event documentation, so they were left out",
                location);
            documentation = null;
        }

        return new(type.Name, properties.Read(type), Tags.Of(type))
        {
            DeclaredAt = SourceOrigin.Of(type),
            Description = Documentation.SummaryOf(type),
            Documentation = documentation,
            Id = !string.IsNullOrWhiteSpace(id) && !string.Equals(id, type.Name, StringComparison.Ordinal) ? id : null,
            TypeIdentity = EventProducers.IdentityOf(type),
            Origin = type.GetAttribute(WellKnownTypeNames.EventStoreAttribute)?.GetArgument(0) as string,
            CanInline = type.DeclaringSyntaxReferences.Length > 0 &&
                type.Namespace() == location &&
                IsGenerationOne(type) &&
                !type.HasAttribute(WellKnownTypeNames.TombstoneAttribute) &&
                !type.HasAttribute(WellKnownTypeNames.CompensationForAttribute) &&
                !type.GetAttributes().Any(_ => _.AttributeClass.Is(WellKnownTypeNames.CompensationForAttributeOfT))
        };
    }

    static AttributeData? EventTypeOf(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetAttribute(WellKnownTypeNames.EventTypeAttribute) is { } attribute)
            {
                return attribute;
            }
        }

        return null;
    }

    static bool IsGenerationOne(INamedTypeSymbol type)
    {
        var attribute = EventTypeOf(type);
        var generation = attribute?.GetNamedArgument(GenerationArgument) ?? attribute?.GetArgument(1);

        return generation is null or 1u;
    }

    /// <summary>
    /// Reports everything an event declares that the document cannot say.
    /// </summary>
    /// <param name="type">The type declaring the event.</param>
    /// <param name="location">Where the event lives.</param>
    void ReportWhatIsLost(INamedTypeSymbol type, string location)
    {
        var attribute = EventTypeOf(type);
        var generation = attribute?.GetNamedArgument(GenerationArgument) ?? attribute?.GetArgument(1);

        if (generation is uint declared && declared > 1)
        {
            diagnostics.Information(
                ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart,
                $"The event '{type.Name}' is generation {declared}, and Screenplay describes only the current shape of an event",
                location);
        }

        if (type.HasAttribute(WellKnownTypeNames.TombstoneAttribute))
        {
            diagnostics.Information(
                ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart,
                $"The event '{type.Name}' is a tombstone, which Screenplay has no counterpart for",
                location);
        }

        if (type.HasAttribute(WellKnownTypeNames.CompensationForAttribute) ||
            type.GetAttributes().Any(_ => _.AttributeClass.Is(WellKnownTypeNames.CompensationForAttributeOfT)))
        {
            diagnostics.Information(
                ScreenplayDiagnosticCodes.EventFeatureWithoutCounterpart,
                $"The event '{type.Name}' compensates another event, which Screenplay has no counterpart for",
                location);
        }
    }
}
