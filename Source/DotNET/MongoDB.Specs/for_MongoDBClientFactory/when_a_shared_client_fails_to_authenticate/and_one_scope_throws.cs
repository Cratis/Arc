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

public class and_one_scope_throws : given.a_factory_over_a_native_client
{
    ICachingConnectionResolver _throwingResolver;
    ICachingConnectionResolver _otherResolver;
    ConnectionRequest _throwingRequest;
    ConnectionRequest _otherRequest;

    void Establish()
    {
        _throwingResolver = Substitute.For<ICachingConnectionResolver>();
        _otherResolver = Substitute.For<ICachingConnectionResolver>();
        _throwingRequest = new(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = "a" });
        _otherRequest = new(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = "b" });
        _throwingResolver.When(_ => _.Invalidate(_throwingRequest)).Do(_ => throw new InvalidOperationException("boom"));
    }

    void Because()
    {
        var first = SettingsFor(new MongoDBConnectionResolutionHooks(_throwingResolver, _throwingRequest, TimeProvider.System));
        _factory.Create(first);
        _factory.Create(SettingsFor(new MongoDBConnectionResolutionHooks(_otherResolver, _otherRequest, TimeProvider.System)));

        var connectionId = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var failure = new MongoConnectionException(connectionId, "Opening failed", new MongoAuthenticationException(connectionId, "Authentication failed"));
        _factory.NotifyFailure(MongoClientIdentity.From(first), new ConnectionOpeningFailedEvent(connectionId, new ConnectionSettings(), failure, null));
    }

    [Fact] void should_still_notify_the_other_scope() => _otherResolver.Received(1).Invalidate(_otherRequest);

    static MongoClientSettings SettingsFor(MongoDBConnectionResolutionHooks hooks)
    {
        var settings = MongoClientSettings.FromConnectionString("mongodb://shared-server:27017");
        settings.Credential = MongoCredential.CreateCredential("admin", "shared", "x");
        settings.ClusterConfigurator = hooks.ConfigureCluster;
        return settings;
    }
}
