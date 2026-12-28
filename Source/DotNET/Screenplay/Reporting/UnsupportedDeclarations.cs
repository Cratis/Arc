// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Policies;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Lists recovered and emitted declarations that have no fact kind in this report.
/// </summary>
internal static class UnsupportedDeclarations
{
    /// <summary>Lists the unsupported declarations tracked directly on the recovered model.</summary>
    /// <param name="model">The recovered model.</param>
    /// <returns>The omissions, one per declaration.</returns>
    public static IEnumerable<ScreenplayReportOmission> In(ApplicationModel model) =>
        model.Policies.Select(policy => Omitted("policy", policy.Name)).Concat(model.Slices.SelectMany(In));

    /// <summary>Lists the remaining unsupported declarations using the names and scopes actually emitted.</summary>
    /// <param name="application">The emitted application.</param>
    /// <param name="model">The recovered model, whose policies are already listed.</param>
    /// <returns>The omissions, one per declaration.</returns>
    public static IEnumerable<ScreenplayReportOmission> In(ApplicationSyntax application, ApplicationModel model)
    {
        var recoveredPolicies = model.Policies.Select(policy => PolicyNames.For(policy.Name)).ToHashSet(StringComparer.Ordinal);
        return application.Imports.Select(import => Omitted("import", import.QualifiedName))
            .Concat(application.Policies.Where(policy => !recoveredPolicies.Contains(policy.Name)).Select(policy => Omitted("policy", policy.Name)))
            .Concat(application.Provides.Select(provide => Omitted("provide", provide.Name)))
            .Concat(application.Audiences.Select(audience => Omitted("audience", audience.Name)))
            .Concat(application.Availabilities.Select(availability => Omitted("availability", availability.Name)))
            .Concat(application.EventSources.SelectMany(source => source.Streams.Select(stream => Omitted("stream", stream.Name))
                .Prepend(Omitted("eventsource", source.Name))))
            .Concat(application.Systems.SelectMany(system => system.Abilities.Select(ability => Omitted("ability", ability.Name))
                .Prepend(Omitted("system", system.Name))))
            .Concat(application.Modules.SelectMany(module => module.Provides.Select(provide => Omitted("provide", provide.Name))
                .Concat(module.Features.SelectMany(In))));
    }

    static IEnumerable<ScreenplayReportOmission> In(SliceModel slice) =>
        slice.Reactors.Select(reactor => Omitted("reactor", reactor.Name))
            .Concat(slice.Captures.Select(capture => Omitted("capture", capture.Name)))
            .Concat(slice.Constraints.Select(constraint => Omitted("constraint", constraint.Name)))
            .Concat(slice.Screens.Select(screen => Omitted("screen", screen.Name)));

    static IEnumerable<ScreenplayReportOmission> In(FeatureSyntax feature) =>
        feature.Provides.Select(provide => Omitted("provide", provide.Name))
            .Concat(feature.Features.SelectMany(In))
            .Concat(feature.Slices.SelectMany(In));

    static IEnumerable<ScreenplayReportOmission> In(SliceSyntax slice) =>
        slice.Provides.Select(provide => Omitted("provide", provide.Name))
            .Concat(slice.Graphs.Select(graph => Omitted("graph", graph.Name)))
            .Concat(slice.GraphProjections.Select(projection => Omitted("projection", projection.Name)))
            .Concat(OperationDeclarations.In(slice).Select(operation => Omitted("operation", operation.Name)));

    static ScreenplayReportOmission Omitted(string kind, string name) => new(kind, name, ScreenplayReportOmissionReason.UnsupportedDeclaration);
}
