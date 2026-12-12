// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Introspection;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Availability.given;

/// <summary>
/// A host whose requests carry a rehearsal context: a rehearsal, the caller's availability overrides and its permission.
/// </summary>
public class a_host_with_overrides : an_availability_host
{
    protected IRehearsalAccessor _rehearsals;
    protected RehearsalContext _context = RehearsalContext.Production;

    protected override IEnumerable<Type> Types => [.. base.Types, typeof(SwitchableCommand)];

    protected AvailabilityOverrideManifest Manifest => _root.GetRequiredService<AvailabilityOverrideManifests>().Current;

    protected static string PathOf(Type type) => string.Join(ApplicationStructureBuilder.PathSeparator, ApplicationStructureBuilder.SegmentsOf(type));

    protected static string FeatureOf(Type type) => string.Join(ApplicationStructureBuilder.PathSeparator, ApplicationStructureBuilder.SegmentsOf(type).SkipLast(1));

    /// <summary>
    /// Gets the path a suspension names the slice of a part with, as <see cref="Suspensions.PartPaths"/> names it.
    /// </summary>
    /// <param name="type">The part.</param>
    /// <returns>The suspension path of its slice.</returns>
    protected static string SuspensionSliceOf(Type type)
    {
        var location = Slices.SliceLocation.For(type);
        return $"{location.Module.Value}/{location.Feature.Value}/{location.Slice.Value}";
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        _rehearsals = Substitute.For<IRehearsalAccessor>();
        _rehearsals.Current.Returns(_ => _context);
        services.AddSingleton(_rehearsals);
    }

    /// <summary>
    /// Makes the following requests carry overrides, encoded against the manifest of the host.
    /// </summary>
    /// <param name="permission">The permission of the caller.</param>
    /// <param name="switches">The switched entries, such as <c>audience:Plus</c> or <c>part:Fleet/Billing</c>.</param>
    protected void Override(AvailabilityOverridePermission permission, params (string Entry, AvailabilitySwitch Switch)[] switches) =>
        _context = _context with
        {
            AvailabilityOverrides = AvailabilityOverrideEncoding.Encode(Manifest, switches.ToDictionary(_ => _.Entry, _ => _.Switch)),
            OverridePermission = permission,
            Trust = RehearsalTrust.Development
        };

    /// <summary>
    /// Makes the following requests run in a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The rehearsal.</param>
    protected void InRehearsal(RehearsalDefinition rehearsal) => _context = _context with { Rehearsal = rehearsal, Trust = RehearsalTrust.Development };

    /// <summary>
    /// Decides a part as its own request: what a request resolved is kept for the rest of that request.
    /// </summary>
    /// <param name="part">The part to decide.</param>
    /// <returns>The <see cref="AvailabilityDecision"/>.</returns>
    protected async Task<AvailabilityDecision> Decide(Type part)
    {
        await using var scope = _root.CreateAsyncScope();
        return await _gate.Decide(part, scope.ServiceProvider, CancellationToken.None);
    }

    [Command]
    public record SwitchableCommand;
}
