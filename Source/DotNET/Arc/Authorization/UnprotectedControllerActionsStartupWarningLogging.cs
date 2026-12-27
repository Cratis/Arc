// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization;

#pragma warning disable SA1600 // Elements should be documented

internal static partial class UnprotectedControllerActionsStartupWarningLogging
{
    [LoggerMessage(LogLevel.Warning, "Arc requires authentication by default for commands and queries in its pipelines, but not for controller actions requested directly over HTTP. {Count} controller-based commands and queries have no ASP.NET Core authorization, so ASP.NET Core does not require a signed-in caller for them: {Targets}. Add [Authorize] from Microsoft.AspNetCore.Authorization to the controllers, call RequireAuthorization() on MapControllers(), or configure an ASP.NET Core FallbackPolicy. Add [AllowAnonymous] from Microsoft.AspNetCore.Authorization to actions that must stay public.")]
    internal static partial void UnprotectedControllerActions(this ILogger<UnprotectedControllerActionsStartupWarning> logger, int count, string targets);

    [LoggerMessage(LogLevel.Debug, "Could not check whether controller-based commands and queries are open to callers who are not signed in")]
    internal static partial void CheckFailed(this ILogger<UnprotectedControllerActionsStartupWarning> logger, Exception exception);
}
