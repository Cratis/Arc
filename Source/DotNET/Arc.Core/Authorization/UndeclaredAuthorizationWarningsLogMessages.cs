// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization;

#pragma warning disable SA1600 // Elements should be documented

internal static partial class UndeclaredAuthorizationWarningsLogMessages
{
    [LoggerMessage(LogLevel.Warning, "{Count} commands and queries have no authorization declaration, so Arc does not require a signed-in caller for them: {Targets}. Set Cratis:Arc:RequireAuthenticationByDefault to true to require one, and add [AllowAnonymous] to those that must stay public. Set it to false to keep them open without this warning. Controller actions requested directly over HTTP are not covered by this setting; protect those with the ASP.NET Core FallbackPolicy.")]
    internal static partial void UndeclaredTargets(this ILogger<UndeclaredAuthorizationWarnings> logger, int count, string targets);

    [LoggerMessage(LogLevel.Warning, "{Target} has no authorization declaration and was authorized without a signed-in caller. It would be refused when Cratis:Arc:RequireAuthenticationByDefault is true. Add [AllowAnonymous] if it must stay public. Background code should run it within ISystemExecution.AsSystem(), and a reactor that returns it as a command should have [ExecuteCommandsAsSystem]. This is logged once for each command or query.")]
    internal static partial void UndeclaredTargetExecuted(this ILogger<UndeclaredAuthorizationWarnings> logger, string target);
}
