// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents an <see cref="AuthorizeAttribute"/> that requires a <see cref="Role"/>.
/// </summary>
/// <remarks>
/// The same as <c>[Roles("Maintainer")]</c> with the name of the role taken from the type, so a typo is a compile error and the
/// role is declared where it is defined. Several role types in one attribute mean any one of them, see
/// <see cref="RolesAttribute{TRole1, TRole2}"/>; several attributes mean all of them.
/// </remarks>
/// <typeparam name="TRole">The required <see cref="Role"/>.</typeparam>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RolesAttribute<TRole> : AuthorizeAttribute
    where TRole : Role
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RolesAttribute{TRole}"/> class.
    /// </summary>
    public RolesAttribute() => Roles = RoleNames.Of<TRole>();
}
