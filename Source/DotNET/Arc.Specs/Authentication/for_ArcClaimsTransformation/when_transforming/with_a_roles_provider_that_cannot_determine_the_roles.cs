// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authentication;

namespace Cratis.Arc.AspNetCore.Authentication.for_ArcClaimsTransformation.when_transforming;

public class with_a_roles_provider_that_cannot_determine_the_roles : given.an_arc_claims_transformation
{
    ClaimsPrincipal _result;

    void Establish() => With(_rolesProviders, Provider(RolesResult.Failed("access unavailable")));

    async Task Because() => _result = await _transformation.TransformAsync(_credential);

    [Fact] void should_make_the_caller_anonymous_so_a_protected_endpoint_answers_401() => _result.Identity!.IsAuthenticated.ShouldBeFalse();
    [Fact] void should_not_continue_with_fewer_roles() => _result.IsInRole("Viewer").ShouldBeFalse();
}
