// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.AspNetCore.Authentication;

/// <summary>
/// Log messages for <see cref="ArcClaimsTransformation"/>.
/// </summary>
internal static partial class ArcClaimsTransformationLogMessages
{
    [LoggerMessage(LogLevel.Warning, "A claims transformation or roles provider could not complete the principal: {Reason}")]
    internal static partial void PrincipalNotCompleted(this ILogger logger, string reason);
}
