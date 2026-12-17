// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching;

/// <summary>
/// Reports, at startup, the 25.59 override settings that no longer grant anything.
/// </summary>
/// <param name="options">The Arc options.</param>
/// <param name="logger">The startup logger.</param>
internal sealed class LegacyOverrideSettingsStartup(IOptions<ArcOptions> options, ILogger<LegacyOverrideSettingsStartup> logger) : IHostedService
{
    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
#pragma warning disable CS0618 // Reads the settings kept for 25.59 configuration to report them
        var switching = options.Value.Switching;
        if (switching.UnreadableOverridePermission is not null)
        {
            logger.UnreadableOverridePermissionIgnored(switching.UnreadableOverridePermission);
        }

        if (switching.OverridePermission != AvailabilityOverridePermission.None || !string.IsNullOrWhiteSpace(switching.OverrideRoles))
        {
            logger.LegacyOverrideSettingsIgnored(switching.OverridePermission, switching.OverrideRoles ?? string.Empty);
        }
#pragma warning restore CS0618

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
