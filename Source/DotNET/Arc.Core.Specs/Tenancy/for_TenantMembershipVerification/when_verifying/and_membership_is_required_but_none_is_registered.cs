// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Tenancy.for_TenantMembershipVerification.when_verifying;

public class and_membership_is_required_but_none_is_registered : Specification
{
    Exception _exception;

    void Because()
    {
        using var host = new HostBuilder()
            .UseDefaultServiceProvider(options => options.ValidateScopes = true)
            .AddCratisArcCore(options =>
            {
                options.UseHeaderTenancy();
                options.Tenancy.RequireTenantMembership = true;
            })
            .Build();
        using var scope = host.Services.CreateScope();
        var request = Substitute.For<IHttpRequestContext>();
        request.RequestServices.Returns(scope.ServiceProvider);
        request.Headers.Returns(new Dictionary<string, string> { ["x-cratis-tenant-id"] = "north" });
        using var tenant = TenantIdAccessor.Independent.BeginRequest();
        using var context = HttpRequestContextAccessor.BeginRequest(host.Services.GetRequiredService<IHttpRequestContextAccessor>(), request);
        var accessor = host.Services.GetRequiredService<ITenantIdAccessor>();
        _exception = Catch.Exception(() => _ = accessor.Current);
    }

    [Fact] void should_refuse_the_selected_tenant() => _exception.ShouldBeOfExactType<TenantMembershipDenied>();
}
