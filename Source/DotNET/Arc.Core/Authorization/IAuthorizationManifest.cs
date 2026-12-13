// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Defines access to the application's <see cref="AuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// The manifest is built once, from the roles declared with <see cref="DeclareRoleAttribute"/> or
/// <c>arc.Authorization.DeclareRole(...)</c> and from the roles, policies and scopes the discovered commands and queries
/// declare. Arc builds it while validating authorization at startup, so an invalid declaration stops the application
/// before it accepts traffic.
/// </remarks>
public interface IAuthorizationManifest
{
    /// <summary>
    /// Gets the current <see cref="AuthorizationManifest"/>.
    /// </summary>
    /// <exception cref="InvalidAuthorizationConfiguration">A role declaration is invalid.</exception>
    AuthorizationManifest Current { get; }
}
