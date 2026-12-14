// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents a role the application uses, declared as a type.
/// </summary>
/// <remarks>
/// A role is a type that derives from <see cref="Role"/>. Its name is the name of the role, unless <see cref="RoleAttribute.Name"/> pins
/// another, and its XML documentation summary is its description. Use it on commands and queries with <c>[Roles&lt;Maintainer&gt;]</c>
/// instead of a string, and Arc finds every role type with its types discovery, so there is no list to keep in step:
/// <code>
/// /// &lt;summary&gt;Runs the workspace.&lt;/summary&gt;
/// [Carries("cratis-identity:access-administrator")]
/// public class Maintainer : Role;
/// </code>
/// The role appears in the <see cref="IAuthorizationManifest"/> and at <c>GET /.cratis/authorization</c>. The string forms,
/// <see cref="RolesAttribute"/> and <see cref="DeclareRoleAttribute"/>, keep working and mean the same.
/// </remarks>
public abstract class Role;
