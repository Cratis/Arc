// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization;

#pragma warning disable SA1600 // Elements should be documented

internal static partial class UndeclaredAuthorizationWarningsLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Arc refused {Target} because it has no authorization declaration and the caller is not signed in. Add [AllowAnonymous] if it must stay public. Use ISystemExecution.AsSystem() for background code and [ExecuteCommandsAsSystem] on a reactor that returns the command. To remove Arc's baseline requirement, set Cratis:Arc:RequireAuthenticationByDefault to false.")]
    internal static partial void UndeclaredTargetRefused(this ILogger<UndeclaredAuthorizationWarnings> logger, string target);
}
