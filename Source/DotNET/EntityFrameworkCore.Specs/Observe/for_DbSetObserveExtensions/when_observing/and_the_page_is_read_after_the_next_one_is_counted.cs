// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Cratis.Arc.Queries;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// The re-query for a change is held after it has counted the entities and before it has read the page.
/// </summary>
public class and_the_page_is_read_after_the_next_one_is_counted : a_db_set_observe_context
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(30);

    protected PagingInfo _currentValuePaging;
    protected PagingInfo _replayedPaging;
    protected PagingInfo _pagingAfterTheChange;
    protected int _countedWhileHeld;

    void Establish()
    {
        SetPaging(new Paging(0, 2, true));
        SeedTestData(new TestEntity { Name = "First" }, new TestEntity { Name = "Second" }, new TestEntity { Name = "Third" });
    }

    async Task Because()
    {
        var subject = Observe();
        var emitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var replayed = false;
        using var subscription = subject.Subscribe(_ =>
        {
            if (replayed)
            {
                emitted.TrySetResult();
            }

            replayed = true;
        });

        _slowQueryInterceptor.Arm();
        _slowQueryInterceptor.Block();
        var insert = Task.Run(() => InsertDirectlyIntoDatabase(new TestEntity { Name = "Fourth" }));
        try
        {
            _slowQueryInterceptor.WaitUntilBlocked(_deadline).ShouldBeTrue();
            _countedWhileHeld = _queryContext.TotalItems;
            _currentValuePaging = await ReadPaging(subject, waitForFirstResult: false);
            _replayedPaging = await ReadPaging(subject, waitForFirstResult: true);
        }
        finally
        {
            _slowQueryInterceptor.Release();
        }

        await insert.WaitAsync(_deadline);
        await emitted.Task.WaitAsync(_deadline);
        _pagingAfterTheChange = await ReadPaging(subject, waitForFirstResult: false);
    }

    [Fact] void should_have_counted_the_next_page() => _countedWhileHeld.ShouldEqual(4);
    [Fact] void should_report_the_total_of_the_current_page() => _currentValuePaging.ShouldEqual(new PagingInfo(0, 2, 3));
    [Fact] void should_report_the_total_of_the_replayed_page() => _replayedPaging.ShouldEqual(new PagingInfo(0, 2, 3));
    [Fact] void should_report_the_new_total_once_the_next_page_is_emitted() => _pagingAfterTheChange.ShouldEqual(new PagingInfo(0, 2, 4));

    protected virtual ISubject<IEnumerable<TestEntity>> Observe() => _dbContext.TestEntities.Observe();

    async Task<PagingInfo> ReadPaging(ISubject<IEnumerable<TestEntity>> subject, bool waitForFirstResult) =>
        (await ObservableQueryHttp.CreateResponse(_queryContext, subject, new(waitForFirstResult, _deadline), CancellationToken.None)).Result.Paging;
}
