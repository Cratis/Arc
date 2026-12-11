// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace Cratis.Arc.Commands;

/// <summary>
/// Base of the attributes that select a command read-model key through a command-aware resolver. Declare
/// <c>ResolveKeyWith&lt;TResolver&gt;</c> from the Chronicle package instead of deriving from this.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = true)]
public abstract class CommandKeyResolverDeclarationAttribute : Attribute
{
    /// <summary>Gets the resolver type.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    internal abstract Type ResolverType { get; }
}
