// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ClientCredentialsAccessTokenProvider.when_getting_a_token;

public class with_loopback_http_not_enabled : given.a_client_credentials_provider
{
    Exception _error;

    void Establish() => _options.TokenEndpoint = new("http://localhost/token");

    async Task Because() => _error = await Catch.Exception(async () => await _provider.GetToken(_options, CancellationToken.None));

    [Fact] void should_reject_the_endpoint() => _error.ShouldBeOfExactType<ConnectionResolverTokenEndpointMustUseHttps>();
    [Fact] void should_not_send_a_request() => _sentRequest.ShouldBeNull();
}
