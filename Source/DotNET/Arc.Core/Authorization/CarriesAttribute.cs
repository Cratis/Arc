// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// States roles that a holder of a <see cref="Role"/> also holds, by name.
/// </summary>
/// <remarks>
/// Use the name form for roles that are not types of this application, such as the roles of Cratis Identity:
/// <c>[Carries("cratis-identity:access-administrator")]</c>. Prefer <see cref="CarriesAttribute{TRole}"/> for roles of this application.
/// </remarks>
/// <param name="roles">The names of the carried roles.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CarriesAttribute(params string[] roles) : Attribute
{
    /// <summary>
    /// Gets the names of the carried roles.
    /// </summary>
#pragma warning disable CA1819 // Properties should not return arrays - attribute arguments can only be arrays
    public string[] Roles { get; } = roles;
#pragma warning restore CA1819 // Properties should not return arrays
}
