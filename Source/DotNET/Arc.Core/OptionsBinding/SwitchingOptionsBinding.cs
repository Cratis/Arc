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
#pragma warning disable CS0618 // Binds the settings kept for 25.59 configuration
        Member.Of<SwitchingOptions, string?>("RehearsalRoles", Leaves.String, static _ => _.RehearsalRoles, static (o, v) => o.RehearsalRoles = v),
        Member.Of<SwitchingOptions, string?>("OverridePermission", Leaves.String, static _ => _.OverridePermission.ToString(), static (o, v) => o.ReadLegacyOverridePermission(v)),
        Member.Of<SwitchingOptions, string?>("OverrideRoles", Leaves.String, static _ => _.OverrideRoles, static (o, v) => o.OverrideRoles = v)
#pragma warning restore CS0618
    ];
}
