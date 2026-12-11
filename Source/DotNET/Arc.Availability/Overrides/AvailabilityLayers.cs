// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Suspensions;
using Cratis.Arc.Introspection;
using Cratis.Arc.Rehearsals;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Represents what is layered on top of production availability for one request: the preset of its rehearsal and the overrides of its caller.
/// </summary>
/// <remarks>
/// The order is gates and real grants, then the rehearsal preset, then the overrides. Suspensions, real or from the preset, are never
/// overridable. Overrides that cannot be decoded are dropped and logged; they never fail the request.
/// </remarks>
[IgnoreConvention]
public class AvailabilityLayers
{
    readonly Lazy<State> _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="AvailabilityLayers"/> class.
    /// </summary>
    /// <param name="rehearsals">The <see cref="IRehearsalAccessor"/> giving the rehearsal context of the request.</param>
    /// <param name="manifests">The <see cref="AvailabilityOverrideManifests"/> the overrides are decoded against.</param>
    /// <param name="declared">The declared audiences; a preset grants only declared audiences.</param>
    /// <param name="logger">The logger.</param>
    public AvailabilityLayers(IRehearsalAccessor rehearsals, AvailabilityOverrideManifests manifests, IDeclaredAudiences declared, ILogger<AvailabilityLayers>? logger = null)
    {
        _state = new(() => Create(rehearsals.Current, manifests, declared, logger ?? NullLogger<AvailabilityLayers>.Instance));
    }

    AvailabilityLayers()
    {
        _state = new(State.Empty);
    }

    /// <summary>
    /// Gets layers that change nothing.
    /// </summary>
    public static AvailabilityLayers None { get; } = new();

    /// <summary>
    /// Gets the rehearsal of the request, or <see langword="null"/> for production.
    /// </summary>
    public RehearsalDefinition? Rehearsal => _state.Value.Rehearsal;

    /// <summary>
    /// Gets the overrides the caller may apply, decoded and limited to its permission.
    /// </summary>
    public AvailabilityOverrides Overrides => _state.Value.Overrides;

    /// <summary>
    /// Gets a value indicating whether nothing is layered on top of production.
    /// </summary>
    public bool IsEmpty => _state.Value.Rehearsal is null && _state.Value.Overrides.IsEmpty;

    /// <summary>
    /// Gets the parts suspended by the rehearsal preset.
    /// </summary>
    public SuspendedParts PresetSuspensions => _state.Value.Suspended;

    /// <summary>
    /// Layers the preset grants and the audience overrides on top of the audiences the caller really holds.
    /// </summary>
    /// <param name="audiences">The audiences the caller holds.</param>
    /// <returns>The audiences that apply to the request.</returns>
    public EffectiveAudiences ApplyTo(EffectiveAudiences audiences)
    {
        var state = _state.Value;
        if (state.Grants.Count == 0 && state.Overrides.EnabledAudiences.Count == 0 && state.Overrides.DisabledAudiences.Count == 0)
        {
            return audiences;
        }

        var matching = new HashSet<AudienceName>(audiences.Matching);
        matching.UnionWith(state.Grants);
        matching.UnionWith(state.Overrides.EnabledAudiences.Select(_ => new AudienceName(_)));
        matching.ExceptWith(state.Overrides.DisabledAudiences.Select(_ => new AudienceName(_)));
        return audiences with { Matching = matching };
    }

    /// <summary>
    /// Gets what the overrides switch for a part. Switching a part off wins over switching it on.
    /// </summary>
    /// <param name="part">The command type, or the type declaring the query.</param>
    /// <returns>The <see cref="AvailabilitySwitch"/>.</returns>
    public AvailabilitySwitch SwitchOf(Type part)
    {
        var overrides = _state.Value.Overrides;
        if (overrides.EnabledPaths.Count == 0 && overrides.DisabledPaths.Count == 0)
        {
            return AvailabilitySwitch.None;
        }

        var segments = ApplicationStructureBuilder.SegmentsOf(part);
        if (overrides.DisabledPaths.Any(path => ApplicationStructureBuilder.IsWithin(segments, path)))
        {
            return AvailabilitySwitch.Off;
        }

        return overrides.EnabledPaths.Any(path => ApplicationStructureBuilder.IsWithin(segments, path)) ? AvailabilitySwitch.On : AvailabilitySwitch.None;
    }

    static State Create(RehearsalContext context, AvailabilityOverrideManifests manifests, IDeclaredAudiences declared, ILogger logger)
    {
        var grants = (context.Rehearsal?.Grants ?? [])
            .Select(_ => new AudienceName(_))
            .Where(declared.IsDeclared)
            .ToHashSet();
        var suspended = context.Rehearsal is { Suspends.Count: > 0 } rehearsal ? new SuspendedParts(rehearsal.Suspends) : SuspendedParts.None;

        var overrides = AvailabilityOverrides.None;
        if (context.AvailabilityOverrides is { } text)
        {
            if (AvailabilityOverrideEncoding.TryDecode(text, manifests.Current, out var decoded, out var failure))
            {
                overrides = decoded.PermittedBy(context.OverridePermission);
            }
            else
            {
                logger.OverridesDropped(failure);
            }
        }

        return new(context.Rehearsal, grants, suspended, overrides);
    }

    sealed record State(RehearsalDefinition? Rehearsal, IReadOnlySet<AudienceName> Grants, SuspendedParts Suspended, AvailabilityOverrides Overrides)
    {
        public static State Empty() => new(null, new HashSet<AudienceName>(), SuspendedParts.None, AvailabilityOverrides.None);
    }
}
