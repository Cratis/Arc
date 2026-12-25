// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Exempts a command, a read model with its queries, or all of them in an assembly from
/// <see cref="ArcOptions.RequireAuthenticationByDefault"/> and its warnings.
/// </summary>
/// <remarks>
/// <para>
/// For libraries whose commands and queries run in a host the library does not configure, and that control access to them in another way.
/// On an assembly it covers only the types that assembly declares, never those of the application hosting it,
/// also when an application type inherits from one of them.
/// </para>
/// <para>
/// This is not an anonymous declaration: explicit declarations and all other <see cref="IFallbackAuthorizationEvaluator"/> implementations
/// still apply. A target nothing else protects is open to everyone who can reach it. In an application, use anonymous access instead.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class, Inherited = false)]
public sealed class ExemptFromAuthenticationByDefaultAttribute : Attribute
{
    /// <summary>
    /// Checks whether a target, the type it is used on, or that type's assembly is exempt.
    /// </summary>
    /// <param name="target">The command type, query method or read model type.</param>
    /// <returns>True when the target is exempt.</returns>
    /// <remarks>An inherited method belongs to the type it was read from, so an application type never becomes exempt through its base type.</remarks>
    internal static bool AppliesTo(MemberInfo target) =>
        (target as Type ?? target.ReflectedType ?? target.DeclaringType) is { } type &&
        (type.IsDefined(typeof(ExemptFromAuthenticationByDefaultAttribute), false) ||
            type.Assembly.IsDefined(typeof(ExemptFromAuthenticationByDefaultAttribute), false));
}
