// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Connections;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_creating_client;

public class with_a_socks5_proxy : given.a_factory_over_a_native_client
{
    const string Host = "proxy.example";
    const int Port = 1080;
    const string User = "spec-proxy-user";
    const string Password = "spec-proxy-password";

    void Establish() => _options.EnableResilience = false;

    [Theory]
    [InlineData("other-proxy.example", Port, User, Password)]
    [InlineData(Host, 1081, User, Password)]
    [InlineData(Host, Port, "another-user", Password)]
    [InlineData(Host, Port, User, "another-password")]
    [InlineData(Host, Port, null, Password)]
    public void should_not_share_between_different_proxy_settings(string host, int port, string? user, string password)
    {
        var client = _factory.Create(WithProxy());

        _factory.Create(WithProxy(host, port, user, password)).ShouldNotBeSame(client);
    }

    [Fact]
    public void should_share_between_equivalent_proxy_settings()
    {
        var client = _factory.Create(WithProxy());

        _factory.Create(WithProxy()).ShouldBeSame(client);
    }

    MongoClientSettings WithProxy(string host = Host, int port = Port, string? user = User, string password = Password)
    {
        var settings = _settings.Clone();
        var authentication = user is null ? Socks5AuthenticationSettings.None : Socks5AuthenticationSettings.UsernamePassword(user, password);
        settings.Socks5ProxySettings = new(host, port, authentication);
        return settings;
    }
}
