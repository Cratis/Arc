// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Arc.Connections.for_EndpointDescription;

public class when_describing_a_failing_endpoint : Specification
{
    static readonly Uri _endpoint = new("https://the-user:the-pass@platform.example:8443/connections?code=the-code#the-fragment");

    string _resolutionMessage;
    string _tokenMessage;

    void Because()
    {
        _resolutionMessage = new ConnectionResolutionFailed(_endpoint, HttpStatusCode.Forbidden).Message;
        _tokenMessage = new ConnectionResolverAccessTokenRequestFailed(_endpoint, "client", "scope", HttpStatusCode.Forbidden).Message;
    }

    [Fact] void should_only_name_the_address_when_resolving_fails() => _resolutionMessage.ShouldContain("'https://platform.example:8443/connections'");
    [Fact] void should_only_name_the_address_when_requesting_a_token_fails() => _tokenMessage.ShouldContain("'https://platform.example:8443/connections'");
}
