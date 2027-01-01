// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.OptionsBinding;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.Tenancy.for_TenancyOptions.when_binding_from_configuration;

public class and_tenant_membership_is_required : Specification
{
    ArcOptions _options;
    ArcOptions _defaults;

    void Establish()
    {
        _options = new ArcOptions();
        _defaults = new ArcOptions();
    }

    void Because() => ArcOptionsBinder.Bind(
        _options,
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Tenancy:RequireTenantMembership"] = "true" })
            .Build());

    [Fact] void should_bind_the_option() => _options.Tenancy.RequireTenantMembership.ShouldBeTrue();
    [Fact] void should_be_off_by_default() => _defaults.Tenancy.RequireTenantMembership.ShouldBeFalse();
}
