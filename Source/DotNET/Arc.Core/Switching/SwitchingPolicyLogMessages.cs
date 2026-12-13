// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Switching;

/// <summary>
/// Log messages for the default <see cref="SwitchingPolicy"/>.
/// </summary>
internal static partial class SwitchingPolicyLogMessages
{
    [LoggerMessage(LogLevel.Warning, "The rehearsal '{Rehearsal}' declares availability gates, but no availability engine is registered to evaluate them; it is available to nobody. Add availability with WithAvailability()")]
    internal static partial void NoRehearsalAvailability(this ILogger<SwitchingPolicy> logger, string rehearsal);

    [LoggerMessage(LogLevel.Warning, "The rehearsal '{Rehearsal}' requires the authorization policy '{Policy}', but the host has no authorization policy runtime; nobody satisfies it")]
    internal static partial void NoAuthorizationPolicyRuntime(this ILogger<SwitchingPolicy> logger, string rehearsal, string policy);

    [LoggerMessage(LogLevel.Error, "The rehearsal '{Rehearsal}' requires the authorization policy '{Policy}', which is not configured correctly; nobody satisfies it")]
    internal static partial void InvalidAuthorizationPolicy(this ILogger<SwitchingPolicy> logger, string rehearsal, string policy, Exception exception);
}
