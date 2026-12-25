// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.MongoDB.for_MongoCollectionExtensions.when_observing_a_page;

/// <summary>
/// The page is unchanged and the recount equals the assigned total, but the last emission still states the previous one.
/// </summary>
public class and_an_insert_off_the_page_matches_the_total_the_application_assigned : given.a_server_backed_observation
{
    PagingInfo _paging;

    void Establish()
    {
        PageByName(0, 2);
        _documents = [new(Guid.NewGuid(), "A"), new(Guid.NewGuid(), "B"), new(Guid.NewGuid(), "C")];
    }

    async Task Because()
    {
        await StartObserving();
        _queryContext.TotalItems = 4;
        var inserted = new ObservedDocument(Guid.NewGuid(), "D");
        _documents.Add(inserted);
        PushChange(InsertOf(inserted));
        await NextEmission();
        _paging = ObservableQueryPaging.PagingFor(Replayed(), _queryContext);
    }

    [Fact] void should_replay_the_page_with_the_recounted_total() => _paging.TotalItems.ShouldEqual(4L);
}
