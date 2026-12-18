// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Switching;

/// <summary>
/// Log messages for <see cref="LegacyOverrideSettingsStartup"/>.
/// </summary>
internal static partial class LegacyOverrideSettingsStartupLogging
{
    [LoggerMessage(LogLevel.Warning, "Cratis:Arc:Switching:OverridePermission ({Permission}) and OverrideRoles grant nothing; declare AllowsOverrides on the rehearsal instead")]
    internal static partial void LegacyOverrideSettingsIgnored(this ILogger<LegacyOverrideSettingsStartup> logger, AvailabilityOverridePermission permission);

    [LoggerMessage(LogLevel.Warning, "Cratis:Arc:Switching:OverridePermission names no permission and grants nothing; declare AllowsOverrides on the rehearsal instead")]
    internal static partial void UnreadableOverridePermissionIgnored(this ILogger<LegacyOverrideSettingsStartup> logger);

    [LoggerMessage(LogLevel.Warning, "Cratis:Arc:Switching:RehearsalRoles is configured and the default switching policy narrows rehearsal selection with it: outside Development a caller must also hold one of these roles. Arc does not apply this check to a custom ISwitchingPolicy; delegate to SwitchingPolicy.AccessTo to reuse it. Declare who may select a rehearsal with AvailableFor or Authorize instead")]
    internal static partial void LegacyRehearsalRolesNarrowSelection(this ILogger<LegacyOverrideSettingsStartup> logger);
}
