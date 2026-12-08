// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Introspection;

/// <summary>
/// The answer of <c>GET /.cratis/context</c>: how a development tool presents the selected tenant and user.
/// </summary>
/// <param name="TenantHeader">The header that selects the tenant, or <see langword="null"/> when something else does (a query, a claim, a subdomain, a fixed tenant or a custom resolver).</param>
/// <param name="ReplaceIdentityHeaders">Whether <paramref name="Headers"/> carry the identity, so the tool leaves out the Microsoft headers.</param>
/// <param name="Headers">The headers the tool sends.</param>
public record DevelopmentContext(string? TenantHeader, bool ReplaceIdentityHeaders, IEnumerable<DevelopmentHeader> Headers);
