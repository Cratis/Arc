// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Declares a system owner role the application uses, for the <see cref="IAuthorizationManifest"/>: a role for the
/// organization that owns the solution, surfaced and assignable only in the system owner tenant.
/// </summary>
/// <remarks>
/// It is <see cref="DeclareRoleAttribute"/> for a role that is for the system owner, applied the same way:
/// <code>
/// [assembly: DeclareSystemOwnerRole("Support", Description = "Helps customers on behalf of the system owner")]
/// </code>
/// </remarks>
/// <param name="name">The name of the role. Role names are case-sensitive.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class DeclareSystemOwnerRoleAttribute(string name) : Attribute
{
    /// <summary>
    /// Gets the name of the role.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets or sets a description of what the role is for.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets other roles a holder of this role also holds.
    /// </summary>
#pragma warning disable CA1819 // Properties should not return arrays - attribute arguments can only be arrays
    public string[] Carries { get; set; } = [];
#pragma warning restore CA1819 // Properties should not return arrays

    /// <summary>
    /// Gets or sets a value indicating whether only the operator of the application may assign the role.
    /// </summary>
    public bool OperatorOnly { get; set; }

    /// <summary>
    /// Gets the <see cref="RoleDeclaration"/> this attribute declares.
    /// </summary>
    /// <returns>The <see cref="RoleDeclaration"/>, marked for the system owner.</returns>
    public RoleDeclaration ToDeclaration() => new(Name, Description, [.. Carries ?? []], OperatorOnly, SystemOwner: true);
}
