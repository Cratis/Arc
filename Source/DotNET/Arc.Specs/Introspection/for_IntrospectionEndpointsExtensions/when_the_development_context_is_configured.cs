// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Introspection.for_IntrospectionEndpointsExtensions;

[Collection("UsesCurrentDirectory")]
public class when_the_development_context_is_configured : Specification
{
    HttpStatusCode _status;
    JsonNode _context = null!;
    string _cacheControl = string.Empty;

    async Task Because()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.AddCratisArc(options =>
        {
            options.Introspection.RequireAuthentication = false;
            options.Tenancy.HttpHeader = "x-tenant";
            options.DevelopmentContext.ReplaceIdentityHeaders = true;
            options.DevelopmentContext.Headers.Add(new DevelopmentHeader { Name = "x-client-id", Value = "{user.id}", Description = "The subject" });
            options.DevelopmentContext.Headers.Add(new DevelopmentHeader { Name = " ", Value = "ignored" });
        });
        await using var app = builder.Build();
        app.UseCratisArc();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var response = await client.GetAsync("/.cratis/context");
        _status = response.StatusCode;
        _cacheControl = response.Headers.CacheControl?.ToString() ?? string.Empty;
        _context = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        await app.StopAsync();
    }

    [Fact] void should_serve_the_context() => _status.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_name_the_tenant_header() => _context["tenantHeader"]!.GetValue<string>().ShouldEqual("x-tenant");
    [Fact] void should_say_the_identity_headers_are_replaced() => _context["replaceIdentityHeaders"]!.GetValue<bool>().ShouldBeTrue();
    [Fact] void should_list_the_named_headers_only() => _context["headers"]!.AsArray().Count.ShouldEqual(1);
    [Fact] void should_carry_the_header_name() => _context["headers"]![0]!["name"]!.GetValue<string>().ShouldEqual("x-client-id");
    [Fact] void should_carry_the_header_value() => _context["headers"]![0]!["value"]!.GetValue<string>().ShouldEqual("{user.id}");
    [Fact] void should_carry_the_header_description() => _context["headers"]![0]!["description"]!.GetValue<string>().ShouldEqual("The subject");
    [Fact] void should_not_be_cached() => _cacheControl.ShouldContain("no-store");
}
