// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_creating_client;

public class for_different_hosts : Specification
{
    readonly System.Diagnostics.Metrics.Meter _meter = new("MongoDBClientFactory.Specs");
    readonly MeterListener _listener = new();
    readonly List<string> _serverTags = [];
    MongoDBClientFactory _factory;
    IMongoClient _first;
    IMongoClient _second;

    void Establish()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name == "mongodb-commands")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<int>(RecordServerTags);
        _listener.Start();

        _factory = new(
            Substitute.For<IMongoServerResolver>(),
            new Meter<IMongoClient>(_meter),
            Options.Create(new MongoDBOptions { EnableResilience = false }),
            NullLogger<MongoDBClientFactory>.Instance,
            settings =>
            {
                settings.ClusterConfigurator(new ClusterBuilder());
                return Substitute.For<IMongoClient>();
            });
    }

    void Because()
    {
        _first = _factory.Create("mongodb://spec-user:spec-value@first.example:27017");
        _second = _factory.Create("mongodb://spec-user:spec-value@second.example:27017");
        _listener.RecordObservableInstruments();
    }

    void Destroy()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    [Fact] void should_return_distinct_clients() => _first.ShouldNotBeSame(_second);
    [Fact] void should_record_distinct_server_tags_without_credentials() => _serverTags.ShouldContainOnly(["first.example:27017", "second.example:27017"]);

    void RecordServerTags(Instrument instrument, int measurement, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        foreach (var tag in tags)
        {
            if (string.Equals(tag.Key, "Server", StringComparison.Ordinal) && tag.Value is string server)
            {
                _serverTags.Add(server);
            }
        }
    }
}
