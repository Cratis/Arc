// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Introspection;

/// <summary>
/// Represents what a development tool such as Lens is told at <c>GET /.cratis/context</c>, besides the tenant header, which
/// follows <see cref="Tenancy.TenancyOptions"/>.
/// </summary>
public class DevelopmentContextOptions
{
    /// <summary>
    /// Gets or sets whether <see cref="Headers"/> carry the identity, so the tool leaves out the Microsoft
    /// <c>x-ms-client-principal*</c> headers. Set it when your authentication reads other headers.
    /// </summary>
    public bool ReplaceIdentityHeaders { get; set; }

    /// <summary>
    /// Gets or sets the headers the tool sends with the selected user and tenant.
    /// </summary>
    /// <remarks>
    /// A value may use variables the tool fills from the selected user and tenant, such as <c>{user.id}</c>,
    /// <c>{user.name}</c>, <c>{user.roles}</c>, <c>{user.claims.org_id}</c> and <c>{tenant.id}</c>. A header the tool
    /// cannot fill is left out, and the developer can override each value in the tool.
    /// </remarks>
    public IList<DevelopmentHeader> Headers { get; set; } = [];
}
