// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Selects the key of a command read-model parameter through an <see cref="ICommandKeyResolver{TCommand}"/> resolved from the command's services.
/// </summary>
/// <typeparam name="TResolver">The resolver type; it must implement <see cref="ICommandKeyResolver{TCommand}"/> for the declaring command.</typeparam>
/// <remarks>
/// It is exclusive with <see cref="LookUpByAttribute"/> and <c>[LookUpBy&lt;TKeyProvider&gt;]</c> on the same parameter.
/// It is supported on Handle, Provide and discoverable validator constructor parameters of the command. A validator of a nested
/// model is not pre-resolved and fails closed.
/// </remarks>
public sealed class ResolveKeyWithAttribute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TResolver> : CommandKeyResolverDeclarationAttribute
    where TResolver : class
{
    /// <inheritdoc/>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    internal override Type ResolverType => typeof(TResolver);
}
