// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Connections;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_a_shared_client_fails_to_authenticate;

public class and_a_scope_moved_to_another_client : given.a_factory_over_a_native_client
{
    ICachingConnectionResolver _resolver;
    ConnectionRequest _request;
    MongoClientSettings _old;

    void Establish()
    {
        _resolver = Substitute.For<ICachingConnectionResolver>();
        _request = new(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = "a" });
    }

    void Because()
    {
        var hooks = new MongoDBConnectionResolutionHooks(_resolver, _request, TimeProvider.System);
        _old = SettingsFor(hooks, "x");
        _factory.Create(_old);
        _factory.Create(SettingsFor(hooks, "rotated"));

        var connectionId = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var failure = new MongoConnectionException(connectionId, "Opening failed", new MongoAuthenticationException(connectionId, "Authentication failed"));
        _factory.NotifyFailure(MongoClientIdentity.From(_old), new ConnectionOpeningFailedEvent(connectionId, new ConnectionSettings(), failure, null));
    }

    [Fact] void should_not_notify_the_scope_for_the_old_client() => _resolver.DidNotReceive().Invalidate(_request);

    static MongoClientSettings SettingsFor(MongoDBConnectionResolutionHooks hooks, string secret)
    {
        var settings = MongoClientSettings.FromConnectionString("mongodb://shared-server:27017");
        settings.Credential = MongoCredential.CreateCredential("admin", "shared", secret);
        settings.ClusterConfigurator = hooks.ConfigureCluster;
        return settings;
    }
}
