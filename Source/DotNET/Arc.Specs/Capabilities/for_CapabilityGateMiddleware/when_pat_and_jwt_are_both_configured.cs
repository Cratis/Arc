// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cratis.Arc.Capabilities.for_CapabilityGateMiddleware;

public class when_pat_and_jwt_are_both_configured : given.a_capability_gate
{
    const string _issuer = "spec-issuer";
    const string _audience = "spec-audience";
    static readonly SymmetricSecurityKey _key = new("test signing key for these specs only"u8.ToArray());

    protected override void Configure(IServiceCollection services)
    {
        services.AddSingleton(new PatCapableCallerInstallation());
        services.AddSingleton<CredentialPresentationGate>();
        services.AddAuthentication("product-oauth").AddJwtBearer("product-oauth", options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = _issuer,
                ValidAudience = _audience,
                IssuerSigningKey = _key
            };
        });
    }

    [Theory]
    [InlineData(true, true, StatusCodes.Status200OK)]
    [InlineData(false, true, StatusCodes.Status200OK)]
    [InlineData(true, false, StatusCodes.Status401Unauthorized)]
    [InlineData(false, false, StatusCodes.Status401Unauthorized)]
    public async Task should_admit_only_the_credential_accepted_by_its_verifiers(bool pat, bool valid, int status)
    {
        _context.Features.Get<IHttpRequestFeature>()!.RawTarget = "/mcp";
        _context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(AcceptsOAuthCapability.Instance), "spec capability"));
        _context.Request.Headers.Authorization = $"Bearer {(pat ? "direct_pat_example" : Token(valid ? _audience : "other-audience"))}";
        _verified.GetCurrent().Returns(pat && !valid
            ? new CallerResolution(null, CallerRefusal.SourceRefused)
            : new CallerResolution(_person with { CredentialKind = pat ? CallerCredentialKind.PersonalAccessToken : CallerCredentialKind.OAuthGrant }, null));

        await Invoke();

        (_context.Response.StatusCode, _nextRan).ShouldEqual((status, valid));
    }

    static string Token(string audience) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = _issuer,
        Audience = audience,
        Subject = new ClaimsIdentity([new Claim("sub", "person")]),
        SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
    });
}
