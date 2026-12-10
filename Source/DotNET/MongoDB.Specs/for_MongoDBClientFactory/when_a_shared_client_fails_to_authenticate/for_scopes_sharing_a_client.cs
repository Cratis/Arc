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

public class for_scopes_sharing_a_client : given.a_factory_over_a_native_client
{
    ICachingConnectionResolver _firstResolver;
    ICachingConnectionResolver _secondResolver;
    ConnectionRequest _firstRequest;
    ConnectionRequest _secondRequest;
    MongoClientSettings _first;

    void Establish()
    {
        _firstResolver = Substitute.For<ICachingConnectionResolver>();
        _secondResolver = Substitute.For<ICachingConnectionResolver>();
        _firstRequest = new(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = "a" });
        _secondRequest = new(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = "b" });
    }

    void Because()
    {
        _first = SettingsFor(new MongoDBConnectionResolutionHooks(_firstResolver, _firstRequest, TimeProvider.System));
        _factory.Create(_first);
        _factory.Create(SettingsFor(new MongoDBConnectionResolutionHooks(_secondResolver, _secondRequest, TimeProvider.System)));

        var connectionId = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var failure = new MongoConnectionException(connectionId, "Opening failed", new MongoAuthenticationException(connectionId, "Authentication failed"));
        _factory.NotifyFailure(MongoClientIdentity.From(_first), new ConnectionOpeningFailedEvent(connectionId, new ConnectionSettings(), failure, null));
    }

    [Fact] void should_drop_the_resolution_of_the_scope_that_created_the_client() => _firstResolver.Received(1).Invalidate(_firstRequest);
    [Fact] void should_drop_the_resolution_of_the_scope_that_shares_the_client() => _secondResolver.Received(1).Invalidate(_secondRequest);

    static MongoClientSettings SettingsFor(MongoDBConnectionResolutionHooks hooks)
    {
        var settings = MongoClientSettings.FromConnectionString("mongodb://shared-server:27017");
        settings.Credential = MongoCredential.CreateCredential("admin", "shared", "x");
        settings.ClusterConfigurator = hooks.ConfigureCluster;
        return settings;
    }
}
