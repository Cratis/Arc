// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authentication;

namespace Cratis.Arc.AspNetCore.Authentication.for_ArcClaimsTransformation.when_transforming;

public class with_a_roles_provider : given.an_arc_claims_transformation
{
    IProvideRoles _provider;
    ClaimsPrincipal _first;
    ClaimsPrincipal _second;

    void Establish()
    {
        _provider = Provider(RolesResult.Provided(["Editor"]));
        With(_rolesProviders, _provider);
    }

    async Task Because()
    {
        _first = await _transformation.TransformAsync(_credential);

        // ASP.NET Core may transform the same principal again within one request.
        _second = await _transformation.TransformAsync(_credential);
    }

    [Fact] void should_add_the_roles() => _first.IsInRole("Editor").ShouldBeTrue();
    [Fact] void should_keep_the_roles_the_credential_carried() => _first.IsInRole("Viewer").ShouldBeTrue();
    [Fact] void should_ask_the_provider_once_per_request() => _provider.Received(1).GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<Cratis.Arc.Http.IHttpRequestContext>());
    [Fact] void should_answer_the_same_principal_again() => _second.ShouldEqual(_first);
}
