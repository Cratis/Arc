// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication.for_Authentication.when_handling_authentication;

public class with_an_anonymous_caller_and_enrichment : given.an_enriching_authentication_system
{
    ITransformClaims _transformation;
    IProvideRoles _provider;
    AuthenticationResult _result;

    void Establish()
    {
        var nobody = Substitute.For<IAuthenticationHandler>();
        nobody.HandleAuthentication(_context).Returns(AuthenticationResult.Anonymous);
        _handlers.GetEnumerator().Returns(_ => new List<IAuthenticationHandler> { nobody }.GetEnumerator());
        _transformation = Substitute.For<ITransformClaims>();
        _provider = Grants("Admin");
        With(_transformations, _transformation);
        With(_rolesProviders, _provider);
    }

    async Task Because() => _result = await _authentication.HandleAuthentication(_context);

    [Fact] void should_stay_anonymous() => _result.ShouldEqual(AuthenticationResult.Anonymous);
    [Fact] void should_not_run_a_transformation() => _transformation.DidNotReceive().Transform(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>());
    [Fact] void should_not_ask_a_roles_provider() => _provider.DidNotReceive().GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>());
}
