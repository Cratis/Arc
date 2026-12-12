// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Arc.Screenplay.Emission.Captures;

/// <summary>
/// Builds the Screenplay <c>capture</c> declaration for a stateful once-only capture.
/// </summary>
/// <param name="naming">The <see cref="IScreenplayNaming"/> used for name conversion.</param>
public class CaptureSyntaxBuilder(IScreenplayNaming naming)
{
    /// <summary>
    /// Builds the capture declaration.
    /// </summary>
    /// <param name="capture">The capture to build for.</param>
    /// <returns>The <see cref="CaptureSyntax"/>.</returns>
    public CaptureSyntax Build(CaptureModel capture)
    {
        var location = SourceLocation.Start;
        var settings = capture.SourceEvents
            .Select(_ => new CaptureSourceSettingSyntax(CaptureEventsSource.FromSetting, naming.ToDeclarationName(_), location))
            .ToList();
        var appends = capture.Appends.Any() ? capture.Appends : [new CaptureAppendModel(capture.AppendedEvent, capture.Mappings, null)];

        return new(
            naming.ToDeclarationName(capture.Name),
            new CaptureSourceSyntax(CaptureEventsSource.Kind, settings, location),
            naming.ToPropertyName(capture.Key),
            [],
            [.. appends.Select(append => BuildAppend(append, location))],
            [],
            [],
            location)
        {
            KeyIsEventSource = capture.KeyIsEventSource
        };
    }

    CaptureAppendSyntax BuildAppend(CaptureAppendModel append, SourceLocation location)
    {
        var mappings = append.Mappings
            .Select(_ => new PropertyMappingSyntax(naming.ToPropertyName(_.Property), new SourceItemExpressionSyntax(naming.ToPropertyName(_.Field), location), location))
            .ToList();

        return new(naming.ToDeclarationName(append.Event), append.When is { } when ? BuildWhen(when, location) : null, mappings, location);
    }

    CaptureWhenSyntax BuildWhen(CaptureWhenModel when, SourceLocation location) => when.Kind switch
    {
        CaptureConditionKind.Added => new(CaptureWhenKind.Added, [], null, null, null, location),
        CaptureConditionKind.Changed => new(CaptureWhenKind.PropertyChanged, [naming.ToPropertyName(when.Field)], null, null, null, location),
        _ => new(CaptureWhenKind.ValueTransition, [naming.ToPropertyName(when.Field)], when.From, when.To, null, location)
    };
}
