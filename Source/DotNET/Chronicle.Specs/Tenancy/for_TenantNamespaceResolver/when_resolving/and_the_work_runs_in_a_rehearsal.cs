// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Cratis.Arc.Tenancy;
using Cratis.Chronicle;

namespace Cratis.Arc.Chronicle.Tenancy.for_TenantNamespaceResolver.when_resolving;

public class and_the_work_runs_in_a_rehearsal : Specification
{
    TenantNamespaceResolver _resolver;
    EventStoreNamespaceName _result;
    EventStoreNamespaceName _production;

    void Establish()
    {
        var tenantIdAccessor = Substitute.For<ITenantIdAccessor>();
        tenantIdAccessor.Current.Returns(new TenantId("acme"));
        var rehearsalAccessor = Substitute.For<IRehearsalAccessor>();
        var rehearsal = new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);
        rehearsalAccessor.Current.Returns(new RehearsalContext(rehearsal, null, AvailabilityOverridePermission.None, RehearsalTrust.Scope));
        _resolver = new TenantNamespaceResolver(tenantIdAccessor, rehearsalAccessor);
    }

    void Because()
    {
        _result = _resolver.Resolve();
        _production = _resolver.ResolveProduction();
    }

    [Fact] void should_address_the_rehearsal_of_the_tenant() => _result.ShouldEqual(new EventStoreNamespaceName("acme~staging"));
    [Fact] void should_keep_the_tenant_as_the_production_namespace() => _production.ShouldEqual(new EventStoreNamespaceName("acme"));
}
