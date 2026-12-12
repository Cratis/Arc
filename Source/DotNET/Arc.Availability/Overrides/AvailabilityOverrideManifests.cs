// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Suspensions;
using Cratis.Arc.Introspection;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Provides the <see cref="AvailabilityOverrideManifest"/> of the application: its declared audiences and its modules, features and slices.
/// </summary>
/// <param name="declared">The declared audiences, if the host registered any.</param>
/// <param name="manifest">The availability manifest, if the host registered one.</param>
/// <param name="parts">The discovered parts, if the host registered them.</param>
/// <param name="gate">The <see cref="IAvailabilityGate"/>, whose gated parts are included, if the host registered one.</param>
[IgnoreConvention]
public class AvailabilityOverrideManifests(IDeclaredAudiences? declared = null, IAvailabilityManifest? manifest = null, DiscoveredParts? parts = null, IAvailabilityGate? gate = null)
{
    readonly Lock _lock = new();
    AvailabilityManifest? _source;
    AvailabilityOverrideManifest? _current;

    /// <summary>
    /// Gets the current manifest. It is built again when the availability manifest changes.
    /// </summary>
    public AvailabilityOverrideManifest Current
    {
        get
        {
            var source = manifest?.Current;
            lock (_lock)
            {
                if (_current is null || !ReferenceEquals(source, _source))
                {
                    _source = source;
                    _current = Build(source);
                }

                return _current;
            }
        }
    }

    /// <summary>
    /// Gets the module, every feature and the slice a part sits in, as paths: the same segments an override is matched against.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns>The paths, outermost first.</returns>
    static IEnumerable<string> PathsOf(Type part)
    {
        var segments = ApplicationStructureBuilder.SegmentsOf(part);
        for (var length = 1; length <= segments.Count; length++)
        {
            yield return string.Join(ApplicationStructureBuilder.PathSeparator, segments.Take(length));
        }
    }

    AvailabilityOverrideManifest Build(AvailabilityManifest? source)
    {
        var audiences = (declared?.All.Select(_ => _.Value) ?? [])
            .Concat(source?.Audiences.Select(_ => _.Name.Value) ?? []);
        var paths = (parts?.All ?? []).Concat(gate?.GatedParts ?? []).Distinct().SelectMany(PathsOf);
        return AvailabilityOverrideManifest.From(audiences, paths);
    }
}
