// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe.for_ObserveInterceptor.given;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_ObserveInterceptor.when_saving_changes;

#pragma warning disable SA1402, SA1649 // File may only contain a single type, File name should match first type name

public class FirstEntity
{
    public int Id { get; set; }
}

public class SecondEntity
{
    public int Id { get; set; }
}

public class FirstDbContext(DbContextOptions<FirstDbContext> options) : DbContext(options)
{
    public DbSet<FirstEntity> FirstEntities { get; set; }
}

public class SecondDbContext(DbContextOptions<SecondDbContext> options) : DbContext(options)
{
    public DbSet<SecondEntity> SecondEntities { get; set; }
}

/// <summary>
/// Runs an action once while a context is saving, after the interceptors registered before it have run.
/// </summary>
/// <param name="action">The action to run.</param>
public class NestedSave(Action action) : SaveChangesInterceptor
{
    Action? _action = action;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Interlocked.Exchange(ref _action, null)?.Invoke();
        return base.SavingChanges(eventData, result);
    }
}

#pragma warning restore SA1402, SA1649

public class and_another_context_saves_while_the_first_is_saving : an_observe_interceptor
{
    FirstDbContext _first;
    SecondDbContext _second;

    void Establish()
    {
        // The same interceptor instance serves both contexts, as it does for every context built from one set of options.
        _second = new SecondDbContext(new DbContextOptionsBuilder<SecondDbContext>()
            .UseSqlite("Data Source=:memory:")
            .AddInterceptors(_interceptor)
            .Options);
        _second.Database.OpenConnection();
        _second.Database.EnsureCreated();

        // The second context saves after the interceptor has captured the first context's changes and before they are saved.
        _first = new FirstDbContext(new DbContextOptionsBuilder<FirstDbContext>()
            .UseSqlite("Data Source=:memory:")
            .AddInterceptors(_interceptor, new NestedSave(() => _second.SaveChanges()))
            .Options);
        _first.Database.OpenConnection();
        _first.Database.EnsureCreated();
    }

    void Because()
    {
        _first.FirstEntities.Add(new FirstEntity { Id = 1 });
        _second.SecondEntities.Add(new SecondEntity { Id = 1 });
        _first.SaveChanges();
    }

    [Fact] void should_notify_the_first_context_table() => _changeTracker.Received(1).NotifyChange("FirstEntities");
    [Fact] void should_notify_the_second_context_table() => _changeTracker.Received(1).NotifyChange("SecondEntities");

    void Cleanup()
    {
        _first?.Database.CloseConnection();
        _first?.Dispose();
        _second?.Database.CloseConnection();
        _second?.Dispose();
    }
}
