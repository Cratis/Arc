// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// The non-generic invocation contract of <see cref="ICommandKeyResolver{TCommand}"/>, so the framework calls a resolver without reflection.
/// </summary>
/// <remarks>Implement <see cref="ICommandKeyResolver{TCommand}"/> rather than this interface.</remarks>
public interface ICommandKeyResolverInvoker
{
    /// <summary>
    /// Gets the command type the resolver resolves keys for.
    /// </summary>
    Type CommandType { get; }

    /// <summary>
    /// Resolves the read model key for a command instance of <see cref="CommandType"/>.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">The cancellation token of the command execution.</param>
    /// <returns>The key, or <see langword="null"/> when there is none.</returns>
    ValueTask<ReadModelKey?> Resolve(object command, CancellationToken cancellationToken);
}
