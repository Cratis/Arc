// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Authorization.for_AuthorizationPrincipalScope.when_selecting_a_scheme_principal;

public class and_the_tenant_is_restored_after_the_resolver_changed : Tenancy.for_TenantIdAccessor.given.a_verified_tenant_id_accessor
{
    TenantId? _bound;
    TenantId _restored;

    void Because()
    {
        var selected = new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant", "selected")], "scheme"));
        var services = Substitute.For<IServiceProvider>();
        var scope = new AuthorizationPrincipalScope(_principals, new ArcAuthorizationPolicyRuntime([]), _accessor, _resolver);
        using var boundary = AuthorizationExecutionScopes.Begin(services);
        scope.Begin(selected, services, out _bound).Dispose();

        _resolver.Resolve().Returns("changed");
        using (scope.Restore(selected, services, _bound!.Value))
        {
            _restored = _accessor.Current;
        }
    }

    [Fact] void should_capture_the_bound_tenant() => _bound.ShouldEqual(new TenantId("selected"));
    [Fact] void should_restore_the_original_tenant_and_not_resolve_again() => _restored.ShouldEqual(new TenantId("selected"));
}
