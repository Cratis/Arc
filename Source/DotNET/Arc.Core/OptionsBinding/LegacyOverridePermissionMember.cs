// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// Binds the obsolete <c>OverridePermission</c> setting kept for 25.59 configuration.
/// </summary>
/// <remarks>
/// The setting grants nothing. A value that names no permission, or a section with child keys, is kept for the startup warning
/// instead of failing the host, and the configured text is never echoed. Option subclasses bound by the stock binder read the
/// setting here as well, so every binding path reports it the same way.
/// </remarks>
internal sealed class LegacyOverridePermissionMember() : Member(Key)
{
    /// <summary>
    /// The configuration key of the setting within the switching section.
    /// </summary>
    internal const string Key = "OverridePermission";

    const string SwitchingKey = "Switching";

    /// <summary>
    /// Gets the path of the setting within the configuration of an option object bound by the stock binder.
    /// </summary>
    /// <param name="instance">The option object.</param>
    /// <returns>The path, or <see langword="null"/> when the object does not hold the setting.</returns>
    internal static string? PathWithin(object instance) => instance switch
    {
        SwitchingOptions => Key,
        ArcOptions => ConfigurationPath.Combine(SwitchingKey, Key),
        _ => null
    };

    /// <summary>
    /// Reads the setting into an option object after the stock binder bound it without the setting.
    /// </summary>
    /// <param name="instance">The option object.</param>
    /// <param name="config">The configuration section of the option object.</param>
    internal static void ReadAfterStockBinding(object instance, IConfiguration config)
    {
        switch (instance)
        {
            case SwitchingOptions switching:
                switching.ReadLegacyOverridePermission(config.GetSection(Key));
                break;
            case ArcOptions { Switching: { } switching }:
                switching.ReadLegacyOverridePermission(config.GetSection(SwitchingKey).GetSection(Key));
                break;
        }
    }

    /// <inheritdoc/>
    internal override void Bind(object owner, IConfiguration config) =>
        ((SwitchingOptions)owner).ReadLegacyOverridePermission(config.GetSection(Key));
}
