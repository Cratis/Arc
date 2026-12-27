// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Tenancy.for_TenantMembershipVerification.when_verifying;

public class and_membership_configuration_varies
{
    public enum Selection
    {
        Header = 0,
        Claim = 1,
        Fixed = 2,
        Development = 3,
        Custom = 4,
        Derived = 5,
        MissingTenant = 6,
        Background = 7,
        Explicit = 8
    }

    [Theory]
    [InlineData(Selection.Header, false, false, null, "north")]
    [InlineData(Selection.Header, true, false, true, "north")]
    [InlineData(Selection.Header, true, true, null, "north")]
    [InlineData(Selection.Header, true, true, false, null)]
    [InlineData(Selection.Claim, true, false, null, "north")]
    [InlineData(Selection.Fixed, true, false, null, "north")]
    [InlineData(Selection.Development, true, false, null, "north")]
    [InlineData(Selection.Custom, true, false, null, null)]
    [InlineData(Selection.Derived, true, false, null, null)]
    [InlineData(Selection.MissingTenant, true, false, null, "")]
    [InlineData(Selection.Background, true, false, null, "north")]
    [InlineData(Selection.Explicit, true, false, null, "explicit")]
    public void should_apply_the_membership_requirement_only_to_request_selections(
        Selection selection, bool required, bool ingress, bool? membershipAllows, string? expected)
    {
        using var host = new HostBuilder()
            .UseDefaultServiceProvider(options => options.ValidateScopes = true)
            .AddCratisArcCore(options =>
            {
                options.Tenancy.ResolverType = selection switch
                {
                    Selection.Claim => TenantResolverType.Claim,
                    Selection.Fixed => TenantResolverType.Fixed,
                    Selection.Development => TenantResolverType.Development,
                    _ => TenantResolverType.Header
                };
                options.Tenancy.FixedTenantId = "north";
                options.Tenancy.IngressValidatesTenant = ingress;
                options.Tenancy.RequireTenantMembership = required;
            })
            .ConfigureServices(services =>
            {
                if (membershipAllows is { } allows)
                {
                    services.AddScoped<ITenantMembership>(_ => new Membership(allows));
                }
                if (selection is Selection.Custom or Selection.Background)
                {
                    services.AddSingleton<ITenantIdResolver, CustomResolver>();
                }
                if (selection is Selection.Derived)
                {
                    services.AddSingleton<ITenantIdResolver, DerivedResolver>();
                }
            })
            .Build();
        using var scope = host.Services.CreateScope();
        var request = Substitute.For<IHttpRequestContext>();
        request.RequestServices.Returns(scope.ServiceProvider);
        request.Headers.Returns(selection == Selection.MissingTenant
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["x-cratis-tenant-id"] = "north" });
        request.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant_id", "north")], "spec")));
        using var tenant = TenantIdAccessor.Independent.BeginRequest();
        using var context = selection == Selection.Background ? null : HttpRequestContextAccessor.BeginRequest(host.Services.GetRequiredService<IHttpRequestContextAccessor>(), request);
        using var explicitTenant = selection == Selection.Explicit ? host.Services.GetRequiredService<ITenantScope>().Begin("explicit") : null;
        var accessor = host.Services.GetRequiredService<ITenantIdAccessor>();

        if (expected is null)
        {
            Catch.Exception(() => _ = accessor.Current).ShouldBeOfExactType<TenantMembershipDenied>();
        }
        else
        {
            accessor.Current.ShouldEqual(selection == Selection.MissingTenant ? TenantId.NotSet : new TenantId(expected));
        }
    }

    sealed class Membership(bool allows) : ITenantMembership
    {
        public bool IsMember(ClaimsPrincipal principal, TenantId tenantId) => allows;
    }

    sealed class CustomResolver : ITenantIdResolver
    {
        public string Resolve() => "north";
    }

    sealed class DerivedResolver(IOptions<ArcOptions> options) : FixedTenantIdResolver(options);
}
