// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Defines a command-aware, service-backed acquisition of a read model key.
/// </summary>
/// <typeparam name="TCommand">The command the key is computed from.</typeparam>
/// <remarks>
/// Declare it on a command read-model parameter with <see cref="ResolveKeyWithAttribute{TResolver}"/>. The resolver runs after
/// authorization (an unauthorized caller never reaches it) and before validators are constructed. The key it returns feeds the
/// normal protected acquisition, so read protection and admission apply exactly as for <c>[LookUpBy]</c>.
/// A resolver computes keys only: it must not refuse the command for business reasons (refusals belong in validators) and it must
/// not read state without a guard. A resolver that throws fails the command closed (Unauthorized). A <see langword="null"/> key means
/// absent on a nullable parameter (nothing is read) and a refusal on a non-nullable parameter.
/// The result is resolved once per unit of work and shared by every parameter that declares the same resolver.
/// </remarks>
public interface ICommandKeyResolver<TCommand> : ICommandKeyResolverInvoker
{
    /// <inheritdoc/>
    Type ICommandKeyResolverInvoker.CommandType => typeof(TCommand);

    /// <summary>
    /// Resolves the read model key for a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">The cancellation token of the command execution.</param>
    /// <returns>The key, or <see langword="null"/> when there is none.</returns>
    ValueTask<ReadModelKey?> Resolve(TCommand command, CancellationToken cancellationToken);

    /// <inheritdoc/>
    ValueTask<ReadModelKey?> ICommandKeyResolverInvoker.Resolve(object command, CancellationToken cancellationToken) => Resolve((TCommand)command, cancellationToken);
}
