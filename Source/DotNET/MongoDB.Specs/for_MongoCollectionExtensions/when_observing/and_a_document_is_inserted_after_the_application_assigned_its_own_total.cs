// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.MongoDB.for_MongoCollectionExtensions.when_observing;

public class and_a_document_is_inserted_after_the_application_assigned_its_own_total : given.a_server_backed_observation
{
    PagingInfo _previousPaging;
    PagingInfo _currentPaging;

    void Establish() => _documents = [new(Guid.NewGuid(), "A"), new(Guid.NewGuid(), "B"), new(Guid.NewGuid(), "C")];

    async Task Because()
    {
        await StartObserving();
        var previous = Replayed();
        _queryContext.TotalItems = 10;
        var inserted = new ObservedDocument(Guid.NewGuid(), "D");
        _documents.Add(inserted);
        PushChange(InsertOf(inserted));
        await NextEmission();
        _previousPaging = ObservableQueryPaging.PagingFor(previous, _queryContext);
        _currentPaging = ObservableQueryPaging.PagingFor(Replayed(), _queryContext);
    }

    [Fact] void should_let_the_total_of_the_application_win_over_the_previous_emission() => _previousPaging.TotalItems.ShouldEqual(11L);
    [Fact] void should_move_the_total_of_the_application_for_the_current_emission() => _currentPaging.TotalItems.ShouldEqual(11L);
}
