// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication.for_Authentication.when_handling_authentication;

public class with_a_roles_provider_that_cannot_determine_the_roles : given.an_enriching_authentication_system
{
    AuthenticationResult _result;

    void Establish()
    {
        var provider = Substitute.For<IProvideRoles>();
        provider.GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(RolesResult.Failed("access unavailable"));
        With(_rolesProviders, provider);
    }

    async Task Because() => _result = await _authentication.HandleAuthentication(_context);

    [Fact] void should_fail_the_request_rather_than_continue_with_fewer_roles() => _result.Failure.ShouldNotBeNull();
    [Fact] void should_not_authenticate() => _result.IsAuthenticated.ShouldBeFalse();
}
