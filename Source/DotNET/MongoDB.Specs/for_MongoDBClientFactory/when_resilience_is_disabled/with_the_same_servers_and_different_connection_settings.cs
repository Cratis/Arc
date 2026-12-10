// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_resilience_is_disabled;

public class with_the_same_servers_and_different_connection_settings : given.a_client_with_resilience_disabled
{
    IMongoClient _withTls;
    IMongoClient _withReplicaSet;
    IMongoClient _withReadPreference;
    IMongoClient _equivalent;
    IMongoClient _withOwnConfigurator;

    void Because()
    {
        var tls = _settings.Clone();
        tls.UseTls = !_settings.UseTls;
        _withTls = _factory.Create(tls);

        var replicaSet = _settings.Clone();
        replicaSet.ReplicaSetName = "rs-other";
        _withReplicaSet = _factory.Create(replicaSet);

        var readPreference = _settings.Clone();
        readPreference.ReadPreference = ReadPreference.Secondary;
        _withReadPreference = _factory.Create(readPreference);

        _equivalent = _factory.Create(_settings.Clone());

        // Resolved scopes build a new configurator delegate every time; that alone must not create another pool.
        var configurator = _settings.Clone();
        configurator.ClusterConfigurator = _ => { };
        _withOwnConfigurator = _factory.Create(configurator);
    }

    [Fact] void should_not_share_a_client_with_different_tls() => _withTls.ShouldNotBeSame(_client);
    [Fact] void should_not_share_a_client_with_a_different_replica_set() => _withReplicaSet.ShouldNotBeSame(_client);
    [Fact] void should_not_share_a_client_with_a_different_read_preference() => _withReadPreference.ShouldNotBeSame(_client);
    [Fact] void should_share_a_client_when_only_the_configurator_instance_differs() => _withOwnConfigurator.ShouldBeSame(_client);
    [Fact] void should_still_share_a_client_with_equal_settings() => _equivalent.ShouldBeSame(_client);
}
