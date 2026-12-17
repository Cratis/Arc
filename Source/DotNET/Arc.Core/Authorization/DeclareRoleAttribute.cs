// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Declares a role the application uses, for the <see cref="IAuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// Apply it to an assembly that holds commands or queries, or to the entry assembly:
/// <code>
/// [assembly: DeclareRole("Maintainer", Description = "Runs the workspace", Carries = ["cratis-identity:access-administrator"])]
/// </code>
/// </remarks>
/// <param name="name">The name of the role. Role names are case-sensitive.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class DeclareRoleAttribute(string name) : Attribute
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
    /// <returns>The <see cref="RoleDeclaration"/>.</returns>
    public virtual RoleDeclaration ToDeclaration() => new(Name, Description, [.. Carries ?? []], OperatorOnly);
}
