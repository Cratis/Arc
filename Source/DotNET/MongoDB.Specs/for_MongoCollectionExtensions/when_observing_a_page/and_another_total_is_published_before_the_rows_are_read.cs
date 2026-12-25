// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.MongoDB.for_MongoCollectionExtensions.when_observing_a_page;

/// <summary>
/// Another observation of the same query publishes its total after this one has counted and before it has read its rows.
/// </summary>
public class and_another_total_is_published_before_the_rows_are_read : given.a_server_backed_observation
{
    PagingInfo _paging;

    void Establish()
    {
        PageByName(0, 2);
        _documents = [new(Guid.NewGuid(), "A"), new(Guid.NewGuid(), "B"), new(Guid.NewGuid(), "C")];
        _beforeReadingRows = () => _queryContext.PublishObservedTotal(47);
    }

    async Task Because()
    {
        await StartObserving();
        _paging = ObservableQueryPaging.PagingFor(Replayed(), _queryContext);
    }

    [Fact] void should_report_the_total_counted_for_the_page() => _paging.TotalItems.ShouldEqual(3L);
}
