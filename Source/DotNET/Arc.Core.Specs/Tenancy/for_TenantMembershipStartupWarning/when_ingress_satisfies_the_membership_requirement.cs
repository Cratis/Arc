// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Tenancy.for_TenantMembershipStartupWarning;

public class when_ingress_satisfies_the_membership_requirement : given.a_host_with_tenancy
{
    void Establish()
    {
        _ingress = true;
        _requireMembership = true;
    }

    Task Because() => StartHost();

    [Fact] void should_start() => _exception.ShouldBeNull();
    [Fact] void should_not_report_a_configuration_error() => Errors.ShouldEqual(0);
    [Fact] void should_not_report_a_warning() => Warnings.ShouldEqual(0);
}
