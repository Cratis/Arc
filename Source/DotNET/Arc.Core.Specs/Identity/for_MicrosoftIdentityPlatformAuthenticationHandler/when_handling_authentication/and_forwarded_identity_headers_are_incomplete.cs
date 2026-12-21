// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authentication;
using Cratis.Arc.Http;

namespace Cratis.Arc.Identity.for_MicrosoftIdentityPlatformAuthenticationHandler.when_handling_authentication;

public class and_forwarded_identity_headers_are_incomplete : given.a_handler
{
    IHttpRequestContext _context;
    AuthenticationResult _result;

    void Establish()
    {
        _context = Substitute.For<IHttpRequestContext>();
        _context.Headers.Returns(new Dictionary<string, string>
        {
            [MicrosoftIdentityPlatformHeaders.IdentityIdHeader] = IdentityIdFromHeader
        });
    }

    async Task Because() => _result = await _handler.HandleAuthentication(_context);

    [Fact] void should_report_a_rejected_credential() => _result.Failure.ShouldNotBeNull();
    [Fact] void should_not_authenticate_the_request() => _result.IsAuthenticated.ShouldBeFalse();
}
