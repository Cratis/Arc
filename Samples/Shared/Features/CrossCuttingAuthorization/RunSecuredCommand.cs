// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;

namespace Samples.Features.CrossCuttingAuthorization;

/// <summary>
/// Represents a command whose access is decided by <see cref="CrossCuttingAuthorizationCommandFilter"/>.
/// </summary>
/// <param name="Message">The message to echo back from the command execution.</param>
[Command]
[ExemptFromAuthenticationByDefault]
public record RunSecuredCommand(string Message)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <returns>A message indicating when the command was authorized and executed.</returns>
    public string Handle() =>
        $"Command authorized and executed at {DateTimeOffset.UtcNow:HH:mm:ss} — {Message}";
}
