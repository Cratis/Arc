// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Encodings.Web;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Capabilities.for_CapabilityHosting;

public class when_another_applicable_scheme_rejects_a_credential : given.a_selective_capability_host
{
    int _accepted;
    int _rejected;
    int _callsAfterRefusal;

    protected override void ConfigurePipeline(WebApplication app)
    {
        app.UseAuthentication();
    }

    protected override void ConfigureEndpoints(WebApplication app) => _verified.GetCurrent().Returns(new CallerResolution(Caller(), null));

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddAuthentication("product").AddScheme<AuthenticationSchemeOptions, ProductHandler>("product", null);

    async Task Because()
    {
        _rejected = await Request("/mcp-spec", headers: "X-Product-Credential: rejected\r\n");
        _callsAfterRefusal = _selectedCalls;
        _accepted = await Request("/mcp-spec");
    }

    [Fact] void should_refuse_the_request_with_a_rejected_credential() => _rejected.ShouldEqual(401);
    [Fact] void should_not_dispatch_the_refused_request() => _callsAfterRefusal.ShouldEqual(0);
    [Fact] void should_admit_the_verified_caller_without_a_rejected_credential() => _accepted.ShouldEqual(200);

    static VerifiedCaller Caller() =>
        new("1", CallerPrincipalKind.Person, CallerCredentialKind.PersonalAccessToken, new("credential"), null, new("person"), null, null, null, null, null, "resource", null, null, null, "test", new HashSet<string>(), new HashSet<string>(), null);

    sealed class ProductHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Request.Headers.ContainsKey("X-Product-Credential") ? AuthenticateResult.Fail("Rejected") : AuthenticateResult.NoResult());
    }
}
