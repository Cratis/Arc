// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing_with_a_context_factory;

/// <summary>
/// The same held re-query as for a registered context, read through contexts that the application creates itself.
/// </summary>
public class and_the_page_is_read_after_the_next_one_is_counted : when_observing.and_the_page_is_read_after_the_next_one_is_counted
{
    DbContextOptions<TestDbContext> _options;
    int _contextsCreated;

    void Establish()
    {
        using var scope = _serviceProvider.CreateScope();
        _options = scope.ServiceProvider.GetRequiredService<DbContextOptions<TestDbContext>>();
    }

    [Fact] void should_read_every_page_through_a_created_context() => _contextsCreated.ShouldBeGreaterThanOrEqual(2);

    protected override ISubject<IEnumerable<TestEntity>> Observe() => _dbContext.TestEntities.ObserveUsing(() =>
    {
        Interlocked.Increment(ref _contextsCreated);
        return new TestDbContext(_options);
    });
}
