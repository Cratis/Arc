// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents a role declared through <see cref="ArcAuthorizationBuilder.DeclareRole(RoleDeclaration)"/>.
/// </summary>
/// <param name="Declaration">The <see cref="RoleDeclaration"/>.</param>
internal sealed record RoleDeclarationRegistration(RoleDeclaration Declaration);
