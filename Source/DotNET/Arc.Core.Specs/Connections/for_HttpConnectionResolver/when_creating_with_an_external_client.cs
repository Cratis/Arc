// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_HttpConnectionResolver;

public class when_creating_with_an_external_client
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_reject_a_client_whose_redirect_policy_cannot_be_verified(bool has_custom_providers)
    {
        using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true });
        var options = new HttpConnectionResolverOptions { Endpoint = new("https://platform.example/connections") };

        var error = Catch.Exception(() => _ = has_custom_providers
            ? new HttpConnectionResolver(options, client, [], TimeProvider.System)
            : new HttpConnectionResolver(options, client));

        error.ShouldBeOfExactType<ArgumentException>();
        ((ArgumentException)error).ParamName.ShouldEqual("httpClient");
    }
}
