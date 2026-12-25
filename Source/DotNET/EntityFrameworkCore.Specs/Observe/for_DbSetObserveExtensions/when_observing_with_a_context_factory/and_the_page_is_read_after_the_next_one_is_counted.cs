// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Cratis.Arc.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing_with_a_context_factory;

/// <summary>
/// The same held re-query as for a registered context, read through contexts that the application creates itself.
/// The facts are stated again here because private facts of a base class do not run for a derived one.
/// </summary>
public class and_the_page_is_read_after_the_next_one_is_counted : when_observing.and_the_page_is_read_after_the_next_one_is_counted
{
    DbContextOptions<TestDbContext> _options;
    int _contextsCreated;

    void Establish() => _options = (DbContextOptions<TestDbContext>)_dbContext.GetService<IDbContextOptions>();

    [Fact] void should_have_counted_the_next_page_through_a_created_context() => _countedWhileHeld.ShouldEqual(4);
    [Fact] void should_report_the_total_of_the_current_page_from_a_created_context() => _currentValuePaging.ShouldEqual(new PagingInfo(0, 2, 3));
    [Fact] void should_report_the_total_of_the_replayed_page_from_a_created_context() => _replayedPaging.ShouldEqual(new PagingInfo(0, 2, 3));
    [Fact] void should_report_the_new_total_once_a_created_context_emits_the_next_page() => _pagingAfterTheChange.ShouldEqual(new PagingInfo(0, 2, 4));
    [Fact] void should_read_every_page_through_a_created_context() => _contextsCreated.ShouldBeGreaterThanOrEqual(2);

    protected override ISubject<IEnumerable<TestEntity>> Observe() => _dbContext.TestEntities.ObserveUsing(() =>
    {
        Interlocked.Increment(ref _contextsCreated);
        return new TestDbContext(_options);
    });
}
