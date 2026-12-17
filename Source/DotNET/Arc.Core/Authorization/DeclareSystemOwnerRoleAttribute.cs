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
public sealed class DeclareSystemOwnerRoleAttribute(string name) : DeclareRoleAttribute(name)
{
    /// <inheritdoc/>
    public override RoleDeclaration ToDeclaration() => base.ToDeclaration() with { SystemOwner = true };
}
