// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Marks a read model Arc ships, which applications cannot annotate, as outside <see cref="ArcOptions.RequireAuthenticationByDefault"/> and its warnings.
/// </summary>
/// <remarks>
/// This is not an anonymous declaration: the application's own <see cref="IFallbackAuthorizationEvaluator"/> implementations still apply.
/// It is internal so an application cannot use it to bypass the setting.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class ExemptFromAuthenticationByDefaultAttribute : Attribute
{
    /// <summary>
    /// Checks whether a target, or the type declaring it, is exempt.
    /// </summary>
    /// <param name="target">The command type, query method or read model type.</param>
    /// <returns>True when the target is exempt.</returns>
    internal static bool AppliesTo(MemberInfo target) =>
        (target as Type ?? target.DeclaringType)?.IsDefined(typeof(ExemptFromAuthenticationByDefaultAttribute), false) == true;
}
