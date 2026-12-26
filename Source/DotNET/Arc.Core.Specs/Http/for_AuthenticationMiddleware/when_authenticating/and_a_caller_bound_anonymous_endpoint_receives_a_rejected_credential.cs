// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authentication;

namespace Cratis.Arc.Http.for_AuthenticationMiddleware.when_authenticating;

public class and_a_caller_bound_anonymous_endpoint_receives_a_rejected_credential : given.an_authentication_middleware
{
    bool _admitted;

    void Establish()
    {
        _metadata = new EndpointMetadata("CallerBoundQuery", "Caller bound query", [], AllowAnonymous: true)
        {
            RejectCredentialsFor = typeof(and_a_caller_bound_anonymous_endpoint_receives_a_rejected_credential)
        };
        _authentication.HandleAuthentication(_httpRequestContext).Returns(Task.FromResult(AuthenticationResult.Failed("Rejected")));
    }

    async Task Because() => _admitted = await _middleware.Authenticate(_httpRequestContext, _metadata);

    [Fact] void should_not_admit_the_request() => _admitted.ShouldBeFalse();
    [Fact] void should_respond_with_401() => _httpRequestContext.Received().SetStatusCode(401);
}
