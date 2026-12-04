// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.given;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBObservation.when_starting;

public class and_the_shared_stream_delivers_a_change_to_a_joined_collection : a_database_watch
{
    ISubject<int> _subject;
    IDisposable _subscription;

    void Establish()
    {
        _subject = MongoDBObservation.Create(
            _watch,
            new HashSet<CollectionNamespace> { new("testdb", "items") },
            _ => Task.FromResult(1),
            value => value,
            NullLogger<MongoDBWatcher>.Instance);
        _subscription = _subject.Subscribe(_ => { });
    }

    async Task Because()
    {
        _worker = _watch.Run("testdb");
        await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    void Destroy()
    {
        _subscription.Dispose();
        (_subject as IDisposable)?.Dispose();
    }

    [Fact] void should_count_the_change_as_observed() => _changesCounted.ShouldContainOnly([("Insert", true)]);
}
