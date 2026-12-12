// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Identity.for_IdentityProvider.when_writing;

public class with_switching_offered_by_the_host : given.an_identity_provider_result_handler
{
    string _writtenJson;

    void Establish()
    {
        var staging = new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);
        var rehearsals = new DeclaredRehearsals([staging]);
        var policy = Substitute.For<ISwitchingPolicy>();
        policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>()).Returns(AvailabilityOverridePermission.Narrow);
        var options = Options.Create(new ArcOptions());
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        var discovery = new SwitchingDiscovery(new RehearsalSelection(rehearsals, policy, options), rehearsals, policy, options, environment);
        var resolver = Substitute.For<IRehearsalResolver>();
        resolver.Resolve(Arg.Any<IHttpRequestContext>()).Returns(RehearsalResolution.Accepted(new(staging, null, AvailabilityOverridePermission.Narrow, RehearsalTrust.Proof)));
        _requestServices.GetService(typeof(SwitchingDiscovery)).Returns(discovery);
        _requestServices.GetService(typeof(IRehearsalResolver)).Returns(resolver);
        _httpRequestContext.Items.Returns(new Dictionary<object, object?>());
        _httpRequestContext.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs")));
        _httpRequestContext
            .When(_ => _.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(call => _writtenJson = call.Arg<string>());
    }

    async Task Because() => await _handler.SetCookieForHttpResponse(new IdentityProviderResult("user", "User", true, true, [], new { }));

    [Fact] void should_report_the_current_rehearsal() => _writtenJson.ShouldContain("\"rehearsal\":\"Staging\"");
    [Fact] void should_report_what_the_caller_can_switch() => _writtenJson.ShouldContain("\"switching\":{\"tenant\":\"fixed\",\"rehearsal\":\"not-allowed\",\"user\":\"fixed\",\"overrides\":\"narrow\"}");
    [Fact] void should_stay_one_json_object() => System.Text.Json.JsonElement.Parse(_writtenJson).ValueKind.ShouldEqual(System.Text.Json.JsonValueKind.Object);
}
