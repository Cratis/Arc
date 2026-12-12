// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// The binding table of <see cref="SwitchingOptions"/>.
/// </summary>
internal static class SwitchingOptionsBinding
{
    /// <summary>
    /// Gets how <see cref="SwitchingOptions"/> is bound.
    /// </summary>
    internal static readonly ObjectType Bound = new(typeof(SwitchingOptions), static () => new SwitchingOptions(), Members);

    static Member[] Members() =>
    [
        Member.Of<SwitchingOptions, bool>("AllowTenantSwitching", Leaves.Bool, static _ => _.AllowTenantSwitching, static (o, v) => o.AllowTenantSwitching = v),
        Member.Of<SwitchingOptions, bool>("AllowRehearsalSwitching", Leaves.Bool, static _ => _.AllowRehearsalSwitching, static (o, v) => o.AllowRehearsalSwitching = v),
        Member.Of<SwitchingOptions, string?>("RehearsalRoles", Leaves.String, static _ => _.RehearsalRoles, static (o, v) => o.RehearsalRoles = v),
        Member.Of<SwitchingOptions, AvailabilityOverridePermission>("OverridePermission", Leaves.AvailabilityOverridePermission, static _ => _.OverridePermission, static (o, v) => o.OverridePermission = v),
        Member.Of<SwitchingOptions, string?>("OverrideRoles", Leaves.String, static _ => _.OverrideRoles, static (o, v) => o.OverrideRoles = v)
    ];
}
