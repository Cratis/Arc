// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authentication;
using Cratis.Arc.Http;

namespace Cratis.Arc.AspNetCore.Authentication.for_ArcClaimsTransformation.when_transforming;

public class with_an_anonymous_principal : given.an_arc_claims_transformation
{
    IProvideRoles _provider;
    ClaimsPrincipal _anonymous;
    ClaimsPrincipal _result;

    void Establish()
    {
        _provider = Provider(RolesResult.Provided(["Admin"]));
        With(_rolesProviders, _provider);
        _anonymous = new ClaimsPrincipal(new ClaimsIdentity());
    }

    async Task Because() => _result = await _transformation.TransformAsync(_anonymous);

    [Fact] void should_leave_the_principal_as_it_is() => _result.ShouldEqual(_anonymous);
    [Fact] void should_not_ask_the_provider() => _provider.DidNotReceive().GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>());
}
