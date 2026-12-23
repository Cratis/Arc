// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.MongoDB.for_MongoCollectionExtensions.when_observing_a_page;

/// <summary>
/// A reader can still hold the replayed emission when the observation publishes the total for the next one.
/// </summary>
public class and_the_previous_emission_is_read_after_a_change : given.a_server_backed_observation
{
    PagingInfo _previousPaging;
    PagingInfo _currentPaging;

    void Establish()
    {
        PageByName(0, 2);
        _documents = [new(Guid.NewGuid(), "A"), new(Guid.NewGuid(), "B"), new(Guid.NewGuid(), "C")];
    }

    async Task Because()
    {
        await StartObserving();
        var previous = Replayed();
        var inserted = new ObservedDocument(Guid.NewGuid(), "Aa");
        _documents.Add(inserted);
        PushChange(InsertOf(inserted));
        await NextEmission();

        _previousPaging = ObservableQueryPaging.PagingFor(previous, _queryContext);
        _currentPaging = ObservableQueryPaging.PagingFor(Replayed(), _queryContext);
    }

    [Fact] void should_keep_the_total_of_the_previous_emission() => _previousPaging.TotalItems.ShouldEqual(3L);
    [Fact] void should_report_the_new_total_for_the_current_emission() => _currentPaging.TotalItems.ShouldEqual(4L);

    IEnumerable<ObservedDocument> Replayed()
    {
        IEnumerable<ObservedDocument> replayed = [];
        using var subscription = _subject.Subscribe(documents => replayed = documents);
        return replayed;
    }
}
