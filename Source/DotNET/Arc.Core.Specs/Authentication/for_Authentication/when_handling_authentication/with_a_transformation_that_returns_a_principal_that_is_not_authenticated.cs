// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication.for_Authentication.when_handling_authentication;

public class with_a_transformation_that_returns_a_principal_that_is_not_authenticated : given.an_enriching_authentication_system
{
    AuthenticationResult _result;

    void Establish()
    {
        var transformation = Substitute.For<ITransformClaims>();
        transformation.Transform(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(ClaimsTransformationResult.Succeeded(new ClaimsPrincipal(new ClaimsIdentity())));
        With(_transformations, transformation);
    }

    async Task Because() => _result = await _authentication.HandleAuthentication(_context);

    [Fact] void should_fail_the_request() => _result.Failure.ShouldNotBeNull();
}
