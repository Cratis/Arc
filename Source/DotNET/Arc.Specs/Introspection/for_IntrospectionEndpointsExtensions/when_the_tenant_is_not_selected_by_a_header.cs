// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using Cratis.Arc.Tenancy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Introspection.for_IntrospectionEndpointsExtensions;

[Collection("UsesCurrentDirectory")]
public class when_the_tenant_is_not_selected_by_a_header : Specification
{
    JsonNode _context = null!;

    async Task Because()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.AddCratisArc(options =>
        {
            options.Introspection.RequireAuthentication = false;
            options.Tenancy.ResolverType = TenantResolverType.Query;
        });
        await using var app = builder.Build();
        app.UseCratisArc();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        _context = JsonNode.Parse(await client.GetStringAsync("/.cratis/context"))!;
        await app.StopAsync();
    }

    [Fact] void should_have_no_tenant_header() => (_context["tenantHeader"] is null).ShouldBeTrue();
    [Fact] void should_have_no_headers() => _context["headers"]!.AsArray().Count.ShouldEqual(0);
    [Fact] void should_keep_the_microsoft_identity_headers() => _context["replaceIdentityHeaders"]!.GetValue<bool>().ShouldBeFalse();
}
