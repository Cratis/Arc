// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Auditing;

/// <summary>
/// Log messages for auditing.
/// </summary>
internal static partial class AuditLogMessages
{
    [LoggerMessage(LogLevel.Error, "The audited action {Action} could not be recorded")]
    internal static partial void AuditFailed(this ILogger logger, AuditAction action, Exception exception);
}
