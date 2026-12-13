// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;
using Cratis.Arc.Identity;
using Cratis.Arc.Switching;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.given;

public class a_rehearsal_resolver : Specification
{
    protected ArcOptions _options;
    protected IRehearsals _rehearsals;
    protected ISwitchingPolicy _policy;
    protected IHostEnvironment _environment;
    protected IHttpRequestContext _request;
    protected Dictionary<string, string> _headers;
    protected RehearsalResolution _result;

    void Establish()
    {
        _options = new();
        _rehearsals = new DeclaredRehearsals([new RehearsalDefinition("Staging", "Against test systems", ["Preview"], [], RehearsalChronicleSettings.Default)]);
        _policy = Substitute.For<ISwitchingPolicy>();
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(AvailabilityOverridePermission.None);
        _environment = Substitute.For<IHostEnvironment>();
        _environment.EnvironmentName.Returns(Environments.Production);
        _headers = new(StringComparer.OrdinalIgnoreCase);
        _request = Substitute.For<IHttpRequestContext>();
        _request.Headers.Returns(_headers);
        _request.Items.Returns(new Dictionary<object, object?>());
        _request.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user")], "specs")));
    }

    protected void BehindAuthProxy() => _options.ForwardedIdentity = new() { Enabled = true };

    protected void InDevelopment() => _environment.EnvironmentName.Returns(Environments.Development);

    protected void ProvenByAuthProxy(string? rehearsal, string? overrides = null, string? permission = null)
    {
        var headers = new Dictionary<string, string>();
        if (rehearsal is not null)
        {
            headers[RehearsalHeaders.Rehearsal] = rehearsal;
        }

        if (overrides is not null)
        {
            headers[RehearsalHeaders.AvailabilityOverrides] = overrides;
        }

        if (permission is not null)
        {
            headers[RehearsalHeaders.AvailabilityOverridePermission] = permission;
        }

        ForwardedRehearsalProof.Record(_request, new ForwardedIdentityEnvelope("k1", "1700000000", 1700000000, "nonce", []) { Version = ForwardedIdentityEnvelope.V3 }, headers);
    }

    protected async Task Resolve() =>
        _result = await new RehearsalResolver(_rehearsals, _policy, Options.Create(_options), _environment).Resolve(_request);
}
