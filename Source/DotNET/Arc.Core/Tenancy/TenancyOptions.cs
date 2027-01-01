// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Tenancy;

/// <summary>
/// Represents the options for tenancy.
/// </summary>
public class TenancyOptions
{
    /// <summary>
    /// Gets or sets the type of tenant resolver to use.
    /// </summary>
    public TenantResolverType ResolverType { get; set; } = TenantResolverType.Header;

    /// <summary>
    /// Gets or sets whether a trusted ingress verifies caller-to-tenant membership before requests reach the app.
    /// </summary>
    /// <remarks>
    /// Suppresses the startup diagnostic and satisfies <see cref="RequireTenantMembership"/> when no check is registered.
    /// Set this only if the ingress confirms membership on every path into the application and direct access around
    /// it is prevented. Otherwise, register an <see cref="ITenantMembership"/>. A registered check still runs.
    /// </remarks>
    public bool IngressValidatesTenant { get; set; }

    /// <summary>
    /// Gets or sets whether a tenant selected by an HTTP request requires a registered membership check.
    /// </summary>
    /// <remarks>
    /// Off by default. <see cref="IngressValidatesTenant"/> satisfies this requirement when no check is registered.
    /// </remarks>
    public bool RequireTenantMembership { get; set; }

    /// <summary>
    /// Gets or sets whether header-based tenancy requires a host that preserves duplicate HTTP header values.
    /// </summary>
    /// <remarks>
    /// Off by default. When enabled, the HttpListener host refuses to start with the built-in header or subdomain
    /// resolver, whose fallback reads a header. Use ASP.NET Core when duplicate-header preservation is required.
    /// This does not restrict tenant IDs resolved from other sources.
    /// </remarks>
    public bool RequireDuplicateHeaderPreservation { get; set; }

    /// <summary>
    /// Gets or sets whether a <see cref="TenantMembershipDenied"/> thrown by any validator rejects the operation as
    /// unauthorized instead of becoming a validation error.
    /// </summary>
    /// <remarks>
    /// Off by default, which keeps a denial thrown by an existing validator a validation error that a raised allowed
    /// severity can drop. Turning it on is recommended. Reads of the operation's tenant and caller through a validation
    /// context are always strict, whatever this value is.
    /// </remarks>
    public bool StrictValidatorMembership { get; set; }

    /// <summary>
    /// Gets or sets the HTTP header to use for the tenant ID when using <see cref="TenantResolverType.Header"/>.
    /// </summary>
    public string HttpHeader { get; set; } = Constants.DefaultTenantIdHeader;

    /// <summary>
    /// Gets or sets the base domain the application is served from when using <see cref="TenantResolverType.Subdomain"/>.
    /// </summary>
    /// <remarks>
    /// A request host carries a tenant only when it is exactly one label in front of this value - <c>acme.myapp.com</c>
    /// for the base domain <c>myapp.com</c>. Every other host, including the base domain itself, falls back to
    /// <see cref="HttpHeader"/>. It is required for <see cref="TenantResolverType.Subdomain"/> and must be the
    /// registrable domain the application is served from; anything the resolver could not match a tenant host against
    /// - an empty value, a single label, an address literal - throws <see cref="BaseDomainIsNotADomainName"/> rather
    /// than leaving every request to resolve its tenant from the client-supplied header.
    /// </remarks>
    public string BaseDomain { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the query string parameter to use for the tenant ID when using <see cref="TenantResolverType.Query"/>.
    /// </summary>
    public string QueryParameter { get; set; } = "tenantId";

    /// <summary>
    /// Gets or sets the claim type to use for the tenant ID when using <see cref="TenantResolverType.Claim"/>.
    /// </summary>
    public string ClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// Gets or sets the tenant ID every request resolves to when using <see cref="TenantResolverType.Fixed"/> or
    /// <see cref="TenantResolverType.Development"/>.
    /// </summary>
    public string FixedTenantId { get; set; } = Constants.DefaultFixedTenantId;

    /// <summary>
    /// Gets or sets the fixed tenant ID to use when using <see cref="TenantResolverType.Development"/>.
    /// </summary>
    /// <remarks>
    /// This is <see cref="FixedTenantId"/> under its original name - both names read and write the same value, so
    /// configuration and code may use either. When a configuration source supplies both keys, the last one the
    /// binder visits wins; supply only one.
    /// </remarks>
    [Obsolete("Use FixedTenantId (Cratis:Arc:Tenancy:FixedTenantId). This is the same value under its original name and will be removed in a future major version.")]
    public string DevelopmentTenantId
    {
        get => FixedTenantId;
        set => FixedTenantId = value;
    }
}