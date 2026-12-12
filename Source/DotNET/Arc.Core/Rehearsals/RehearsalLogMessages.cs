// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Log messages for rehearsal resolution.
/// </summary>
internal static partial class RehearsalLogMessages
{
    [LoggerMessage(LogLevel.Warning, "A request to '{Path}' asked for the rehearsal '{Rehearsal}' and was refused: {Refusal}")]
    internal static partial void RehearsalRefused(this ILogger logger, string? rehearsal, RehearsalRefusal refusal, string path);

    [LoggerMessage(LogLevel.Information, "A request to '{Path}' sent availability overrides it may not apply; they were dropped")]
    internal static partial void AvailabilityOverridesDropped(this ILogger logger, string path);
}
