// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_creating_client;

public class with_different_tls_settings : given.a_factory_over_a_native_client
{
    IMongoClient _strict;
    IMongoClient _insecure;
    IMongoClient _withPrivateKey;
    IMongoClient _withoutPrivateKey;

    void Establish()
    {
        _options.EnableResilience = false;
        _settings.UseTls = true;
        _settings.SslSettings = new() { CheckCertificateRevocation = false };
    }

    void Because()
    {
        _strict = _factory.Create(_settings);
        var insecure = _settings.Clone();
        insecure.AllowInsecureTls = true;
        _insecure = _factory.Create(insecure);

        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=client.example", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var now = DateTimeOffset.UtcNow;
        using var withPrivateKey = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
        using var withoutPrivateKey = X509CertificateLoader.LoadCertificate(withPrivateKey.RawData);
        var first = _settings.Clone();
        first.SslSettings.ClientCertificates = [withPrivateKey];
        var second = _settings.Clone();
        second.SslSettings.ClientCertificates = [withoutPrivateKey];
        _withPrivateKey = _factory.Create(first);
        _withoutPrivateKey = _factory.Create(second);
    }

    [Fact] void should_not_share_strict_tls_with_insecure_tls() => _strict.ShouldNotBeSame(_insecure);
    [Fact] void should_not_share_when_only_one_client_certificate_has_its_private_key() => _withPrivateKey.ShouldNotBeSame(_withoutPrivateKey);
}
