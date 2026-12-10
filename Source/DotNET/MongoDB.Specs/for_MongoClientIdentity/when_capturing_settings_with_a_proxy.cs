// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Connections;

namespace Cratis.Arc.MongoDB.for_MongoClientIdentity;

public class when_capturing_settings_with_a_proxy : Specification
{
    readonly string _proxyUser = Guid.NewGuid().ToString("N");
    readonly string _proxyPassword = Guid.NewGuid().ToString("N");
    MongoClientIdentity _identity;
    MongoClientIdentity _equivalent;
    string _description;

    void Because()
    {
        var settings = new MongoClientSettings
        {
            UseTls = true,
            SslSettings = new(),
            Socks5ProxySettings = new("proxy.example", Socks5AuthenticationSettings.UsernamePassword(_proxyUser, _proxyPassword))
        };
        var equivalent = settings.Clone();

        _identity = MongoClientIdentity.From(settings);
        settings.AllowInsecureTls = true;
        settings.Socks5ProxySettings = null;
        _equivalent = MongoClientIdentity.From(equivalent);
        _description = _identity.ToString();
    }

    [Fact] void should_keep_the_identity_independent_of_later_settings_changes() => _identity.ShouldEqual(_equivalent);
    [Fact] void should_not_print_the_proxy_username() => _description.ShouldNotContain(_proxyUser);
    [Fact] void should_not_print_the_proxy_password() => _description.ShouldNotContain(_proxyPassword);
}
