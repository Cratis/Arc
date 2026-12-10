// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Extension methods for executing commands at a trusted receipt instant.
/// </summary>
public static class CommandPipelineReceiptExtensions
{
    /// <summary>
    /// Executes the given command at the specified receipt instant, creating a dedicated service scope.
    /// </summary>
    /// <param name="pipeline">The <see cref="ICommandPipeline"/>.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="receivedAt">The receipt instant, from trusted server state such as an event's occurrence time. Never use request input.</param>
    /// <param name="cancellationToken">The cancellation token for the command execution.</param>
    /// <returns>A <see cref="CommandResult"/> representing the result of executing the command.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The receipt instant is the default value.</exception>
    public static async Task<CommandResult> ExecuteReceivedAt(
        this ICommandPipeline pipeline,
        object command,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken = default)
    {
        using var receipt = OperationContextScope.BeginReceivedAt(receivedAt);
        return await pipeline.Execute(command, cancellationToken);
    }

    /// <summary>
    /// Executes the given command at the specified receipt instant within the provided service scope.
    /// </summary>
    /// <param name="pipeline">The <see cref="ICommandPipeline"/>.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="serviceProvider">The provider scoped to the operation, used to resolve handler dependencies.</param>
    /// <param name="receivedAt">The receipt instant, from trusted server state such as an event's occurrence time. Never use request input.</param>
    /// <param name="cancellationToken">The cancellation token for the command execution.</param>
    /// <returns>A <see cref="CommandResult"/> representing the result of executing the command.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The receipt instant is the default value.</exception>
    public static async Task<CommandResult> ExecuteReceivedAt(
        this ICommandPipeline pipeline,
        object command,
        IServiceProvider serviceProvider,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken = default)
    {
        using var receipt = OperationContextScope.BeginReceivedAt(receivedAt);
        return await pipeline.Execute(command, serviceProvider, cancellationToken);
    }
}
