// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Adds to what Arc knows about a <see cref="Role"/> type.
/// </summary>
/// <remarks>
/// Every value is optional. Without <see cref="Name"/> the name of the type is the name of the role, which is what existing
/// tokens and claims have to carry; pin it when a rename of the type must not change the role. Without <see cref="Description"/>
/// the XML documentation summary of the type is used.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RoleAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the name of the role, when it is not the name of the type. Role names are case-sensitive.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets a description of what the role is for, when the XML documentation summary of the type is not it.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether only the operator of the application may assign the role.
    /// </summary>
    public bool OperatorOnly { get; set; }
}
