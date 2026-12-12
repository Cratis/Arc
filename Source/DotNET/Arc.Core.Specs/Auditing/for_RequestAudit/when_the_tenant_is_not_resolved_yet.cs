// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Auditing.for_RequestAudit;

public class when_the_tenant_is_not_resolved_yet : given.an_admitted_request
{
    ITenantIdResolver _resolver;

    void Establish()
    {
        _resolver = Substitute.For<ITenantIdResolver>();
        _tenants = new TenantIdAccessor(_resolver);
        _request.RequestServices.GetService(typeof(ITenantIdAccessor)).Returns(_tenants);
    }

    async Task Because() => await RequestAudit.Admitted(_request, new(null, "v1.0123456789abcdef.AQ", AvailabilityOverridePermission.Narrow, RehearsalTrust.Policy));

    [Fact] void should_not_resolve_the_tenant() => _resolver.DidNotReceive().Resolve();
    [Fact] void should_audit_without_a_tenant() => _recorded.Single().Tenant.ShouldBeNull();
}
