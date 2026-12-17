// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Switching;

/// <summary>
/// Log messages for <see cref="LegacyOverrideSettingsStartup"/>.
/// </summary>
internal static partial class LegacyOverrideSettingsStartupLogging
{
    [LoggerMessage(LogLevel.Warning, "Cratis:Arc:Switching:OverridePermission ({Permission}) and OverrideRoles ('{Roles}') grant nothing; declare AllowsOverrides on the rehearsal instead")]
    internal static partial void LegacyOverrideSettingsIgnored(this ILogger<LegacyOverrideSettingsStartup> logger, AvailabilityOverridePermission permission, string roles);

    [LoggerMessage(LogLevel.Warning, "Cratis:Arc:Switching:OverridePermission '{Value}' names no permission and grants nothing; declare AllowsOverrides on the rehearsal instead")]
    internal static partial void UnreadableOverridePermissionIgnored(this ILogger<LegacyOverrideSettingsStartup> logger, string value);
}
