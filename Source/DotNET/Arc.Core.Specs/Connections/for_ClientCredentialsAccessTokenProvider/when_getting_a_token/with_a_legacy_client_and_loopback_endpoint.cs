// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ClientCredentialsAccessTokenProvider.when_getting_a_token;

public class with_a_legacy_client_and_loopback_endpoint : given.a_client_credentials_provider
{
    ConnectionResolverAccessToken _token;

    void Establish()
    {
        _options.StrictTransport = false;
        _options.TokenEndpoint = new("http://localhost/token");
        _provider = CreateLegacyProvider();
    }

    async Task Because() => _token = await _provider.GetToken(_options, CancellationToken.None);

    [Fact] void should_post_through_the_supplied_client_without_a_loopback_opt_in() => _sentRequest!.RequestUri.ShouldEqual(_options.TokenEndpoint);
    [Fact] void should_return_the_token() => _token.Token.ShouldEqual("the-token");
}
