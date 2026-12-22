// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.MongoDB;

#pragma warning disable MA0048 // File name must match type name

internal static partial class NamingPolicyChangeWarningLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Configuring MongoDB for this host replaced naming policy '{PreviousPolicy}' with '{CurrentPolicy}' for every host in the process, so names change for all of them. Examples: {Differences}. Types already mapped keep their old field names. Set the same naming policy on every host")]
    internal static partial void NamingPolicyChanged(this ILogger<NamingPolicyChangeWarning> logger, string previousPolicy, string currentPolicy, string differences);
}
