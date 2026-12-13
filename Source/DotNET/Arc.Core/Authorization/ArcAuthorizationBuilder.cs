// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents the authorization part of the <see cref="IArcBuilder"/>, reached through <c>arc.Authorization</c>.
/// </summary>
/// <param name="services">The <see cref="IServiceCollection"/> the application is composed in.</param>
public class ArcAuthorizationBuilder(IServiceCollection services)
{
    /// <summary>
    /// Declares a role the application uses, for the <see cref="IAuthorizationManifest"/>.
    /// </summary>
    /// <remarks>
    /// This is the same as applying <see cref="DeclareRoleAttribute"/> to an assembly. Declaring the same role again with
    /// the same content has no effect; declaring it with different content stops the application at startup.
    /// </remarks>
    /// <param name="role">The <see cref="RoleDeclaration"/>.</param>
    /// <returns>The builder, for continuation.</returns>
    public ArcAuthorizationBuilder DeclareRole(RoleDeclaration role)
    {
        ArgumentNullException.ThrowIfNull(role);
        services.AddSingleton(new RoleDeclarationRegistration(role));
        return this;
    }
}
