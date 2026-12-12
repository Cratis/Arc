// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Log messages for rehearsal-scoped configuration.
/// </summary>
internal static partial class RehearsalConfigurationLogMessages
{
    [LoggerMessage(LogLevel.Information, "'{Integration}' has no configuration of its own in the rehearsal '{Rehearsal}' and uses production's '{Section}'. Set it under 'rehearsals:{Rehearsal}:{Section}' to give the rehearsal its own")]
    internal static partial void IntegrationUsesProductionConfiguration(this ILogger logger, string integration, string rehearsal, string section);
}
