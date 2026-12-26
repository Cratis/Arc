// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Capabilities.for_CapabilityGateMiddleware;

public class when_a_forwarding_scheme_reads_another_credential_beside_a_pat : given.a_capability_gate
{
    const string _pat = "Bearer direct_pat_example";

    protected override void Configure(IServiceCollection services)
    {
        services.AddSingleton(new PatCapableCallerInstallation());
        services.AddSingleton<CredentialPresentationGate>();
        services.AddAuthentication("product")
            .AddPolicyScheme("product", null, options => options.ForwardDefault = "product-oauth")
            .AddJwtBearer("product-oauth", options => options.Events = new JwtBearerEvents
            {
                OnMessageReceived = message =>
                {
                    message.Token = message.Request.Headers["X-Product-Token"];
                    return Task.CompletedTask;
                }
            });
    }

    [Theory]
    [InlineData(null, StatusCodes.Status200OK)]
    [InlineData("rejected", StatusCodes.Status401Unauthorized)]
    public async Task should_refuse_only_when_the_other_credential_is_rejected(string? other, int status)
    {
        _context.Features.Get<IHttpRequestFeature>()!.RawTarget = "/mcp";
        _context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, EndpointMetadataCollection.Empty, "spec capability"));
        _context.Request.Headers.Authorization = _pat;
        if (other is not null)
        {
            _context.Request.Headers["X-Product-Token"] = other;
        }

        _verified.GetCurrent().Returns(new CallerResolution(_person, null));

        await Invoke();

        (_context.Response.StatusCode, _nextRan, _context.Request.Headers.Authorization.ToString()).ShouldEqual((status, status == StatusCodes.Status200OK, _pat));
    }
}
