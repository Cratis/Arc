// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Log messages for registering rehearsals with Chronicle.
/// </summary>
internal static partial class ChronicleRehearsalsLogMessages
{
    [LoggerMessage(LogLevel.Information, "Registered rehearsal {Rehearsal} with Chronicle in namespace {Namespace}, merging {AllowMerge}")]
    internal static partial void RehearsalRegistered(this ILogger<ChronicleRehearsals> logger, string rehearsal, string @namespace, bool allowMerge);

    [LoggerMessage(LogLevel.Warning, "Could not register rehearsal {Rehearsal} with Chronicle in namespace {Namespace}; it is tried again on its next use")]
    internal static partial void RehearsalCouldNotBeRegistered(this ILogger<ChronicleRehearsals> logger, string rehearsal, string @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not open the event store of rehearsal {Rehearsal} in namespace {Namespace}; its reactors start on its next use")]
    internal static partial void RehearsalEventStoreCouldNotBeOpened(this ILogger<ChronicleRehearsals> logger, string rehearsal, string @namespace, Exception exception);
}
