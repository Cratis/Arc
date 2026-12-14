// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents an <see cref="AuthorizeAttribute"/> that requires any one of two roles.
/// </summary>
/// <typeparam name="TRole1">The first <see cref="Role"/>.</typeparam>
/// <typeparam name="TRole2">The second <see cref="Role"/>.</typeparam>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RolesAttribute<TRole1, TRole2> : AuthorizeAttribute
    where TRole1 : Role
    where TRole2 : Role
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RolesAttribute{TRole1, TRole2}"/> class.
    /// </summary>
    public RolesAttribute() => Roles = RoleNames.Join(typeof(TRole1), typeof(TRole2));
}
