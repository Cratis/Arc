// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_ClientCredentialsAccessTokenProvider;

public class when_creating_with_an_external_client
{
    [Fact]
    public void should_reject_a_client_whose_redirect_policy_cannot_be_verified()
    {
        using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true });

        var error = Catch.Exception(() => _ = new ClientCredentialsAccessTokenProvider(client, TimeProvider.System));

        error.ShouldBeOfExactType<ArgumentException>();
        ((ArgumentException)error).ParamName.ShouldEqual("httpClient");
    }
}
