// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Security;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_creating_client;

public class with_tls_callbacks : given.a_factory_over_a_native_client
{
    void Establish()
    {
        _options.EnableResilience = false;
        _settings.UseTls = true;
        _settings.SslSettings = new();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_share_only_when_the_same_callback_instance_is_used(bool validateServerCertificate)
    {
        var withoutCallback = _factory.Create(_settings);
        var first = WithCallback(validateServerCertificate);
        var second = WithCallback(validateServerCertificate);

        var client = _factory.Create(first);

        client.ShouldNotBeSame(withoutCallback);
        _factory.Create(second).ShouldNotBeSame(client);
        _factory.Create(first.Clone()).ShouldBeSame(client);
    }

    MongoClientSettings WithCallback(bool validateServerCertificate)
    {
        var settings = _settings.Clone();

        // Clone the delegates so the methods match but the delegate instances differ.
        if (validateServerCertificate)
        {
            RemoteCertificateValidationCallback validate = static (_, _, _, errors) => errors == SslPolicyErrors.None;
            settings.SslSettings.ServerCertificateValidationCallback = (RemoteCertificateValidationCallback)validate.Clone();
        }
        else
        {
            LocalCertificateSelectionCallback select = static (_, _, local, _, _) => local[0];
            settings.SslSettings.ClientCertificateSelectionCallback = (LocalCertificateSelectionCallback)select.Clone();
        }

        return settings;
    }
}
