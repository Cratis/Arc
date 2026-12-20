// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Queries;
using Cratis.Execution;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;

#pragma warning disable SA1402, SA1649 // File may only contain a single type, File name should match first type name
#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities
#pragma warning disable CA1848 // Use LoggerMessage delegates
#pragma warning disable CA2254 // Template should not vary

public class TestEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}

public class AuxiliaryEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class AuxiliaryCountInterceptor : DbCommandInterceptor
{
    int _countQueries;

    public int CountQueries => Volatile.Read(ref _countQueries);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        if (command.CommandText.Contains("AuxiliaryEntities", StringComparison.Ordinal) && command.CommandText.Contains("COUNT(", StringComparison.OrdinalIgnoreCase))
        {
            Interlocked.Increment(ref _countQueries);
        }

        return result;
    }
}

public class QueryFailureInterceptor : DbCommandInterceptor
{
    int _armed;
    int _failures;

    public int Failures => Volatile.Read(ref _failures);

    public void Arm() => Volatile.Write(ref _armed, 1);

    public void Disarm() => Volatile.Write(ref _armed, 0);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        if (Volatile.Read(ref _armed) == 1 && command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            Interlocked.Increment(ref _failures);
            throw new InvalidOperationException("Simulated re-query failure");
        }

        return result;
    }
}

/// <summary>
/// Blocks the observation's main re-query (not its total-count query) until released, and counts how many times
/// it ran. Lets a spec insert a second change while a first re-query is still in flight.
/// </summary>
public class SlowQueryInterceptor : DbCommandInterceptor
{
    readonly ManualResetEventSlim _blocked = new(false);
    readonly ManualResetEventSlim _release = new(true);
    int _armed;
    int _executions;

    public int Executions => Volatile.Read(ref _executions);

    public Action? OnExecuting { get; set; }

    public void Arm() => Volatile.Write(ref _armed, 1);

    public void Block() => _release.Reset();

    public void Release() => _release.Set();

    public bool WaitUntilBlocked(TimeSpan timeout) => _blocked.Wait(timeout);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        if (Volatile.Read(ref _armed) == 1 &&
            command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) &&
            command.CommandText.Contains("TestEntities", StringComparison.Ordinal) &&
            !command.CommandText.Contains("COUNT(", StringComparison.OrdinalIgnoreCase))
        {
            Interlocked.Increment(ref _executions);
            _blocked.Set();
            OnExecuting?.Invoke();
            _release.Wait();
        }

        return result;
    }
}

public class ShadowKeyEntity
{
    public string Name { get; set; } = string.Empty;
}

public class ShadowKeyWithIdEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class SeparateKeyEntity
{
    public int Key { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    public DbSet<TestEntity> TestEntities { get; set; }
    public DbSet<AuxiliaryEntity> AuxiliaryEntities { get; set; }
    public DbSet<ShadowKeyEntity> ShadowKeyEntities { get; set; }
    public DbSet<ShadowKeyWithIdEntity> ShadowKeyWithIdEntities { get; set; }
    public DbSet<SeparateKeyEntity> SeparateKeyEntities { get; set; }

    public DbSet<Dictionary<string, object?>> PropertyBags => Set<Dictionary<string, object?>>("PropertyBag");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ShadowKeyEntity>().Property<int>("ShadowId");
        modelBuilder.Entity<ShadowKeyEntity>().HasKey("ShadowId");
        modelBuilder.Entity<ShadowKeyWithIdEntity>().Property<int>("ShadowId");
        modelBuilder.Entity<ShadowKeyWithIdEntity>().HasKey("ShadowId");
        modelBuilder.Entity<SeparateKeyEntity>().HasKey(entity => entity.Key);
        modelBuilder.SharedTypeEntity<Dictionary<string, object?>>("PropertyBag", entity =>
        {
            entity.IndexerProperty<int>("Id");
            entity.IndexerProperty<string>("Name");
            entity.HasKey("Id");
        });
    }
}

#pragma warning restore SA1402, SA1649

/// <summary>
/// Base context for SQLite observe extension specs.
/// Uses SQLite in-memory database for testing in-process change notifications via ObserveInterceptor.
/// </summary>
public class a_db_set_observe_context : Specification
{
    protected TestDbContext _dbContext;
    protected IQueryContextManager _queryContextManager;
    protected IServiceProvider _serviceProvider;
    protected IEntityChangeTracker _entityChangeTracker;
    protected QueryContext _queryContext;
    protected ILogger _logger;
    protected AuxiliaryCountInterceptor _auxiliaryCountInterceptor;
    protected QueryFailureInterceptor _queryFailureInterceptor;
    protected SlowQueryInterceptor _slowQueryInterceptor;
    SqliteConnection _connection;

    void Establish()
    {
        // Default query context - tests can override in their own Establish
        _queryContext = new QueryContext("[Test]", CorrelationId.New(), Paging.NotPaged, Sorting.None);

        // Create a shared SQLite in-memory connection
        // This connection must stay open for the lifetime of the test
        // Otherwise the in-memory database will be destroyed
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        // Set up service collection
        _auxiliaryCountInterceptor = new AuxiliaryCountInterceptor();
        _queryFailureInterceptor = new QueryFailureInterceptor();
        _slowQueryInterceptor = new SlowQueryInterceptor();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder
            .SetMinimumLevel(LogLevel.Warning)
            .AddConsole());
        services.AddEntityFrameworkCoreObservation();

        // Use a mocked QueryContextManager that returns the _queryContext field
        _queryContextManager = Substitute.For<IQueryContextManager>();
        _queryContextManager.Current.Returns(_ => _queryContext);
        services.AddSingleton(_queryContextManager);

        // Register the connection as a singleton so all DbContext instances share it
        services.AddSingleton(_connection);

        // Register DbContext with the shared connection so all scoped instances use the same database
        services.AddDbContext<TestDbContext>((serviceProvider, options) =>
        {
            var connection = serviceProvider.GetRequiredService<SqliteConnection>();
            var entityChangeTracker = serviceProvider.GetRequiredService<IEntityChangeTracker>();
            var interceptorLogger = serviceProvider.GetRequiredService<ILogger<ObserveInterceptor>>();
            options.UseSqlite(connection)
                   .AddInterceptors(new ObserveInterceptor(entityChangeTracker, interceptorLogger), _auxiliaryCountInterceptor, _queryFailureInterceptor, _slowQueryInterceptor);
        });

        _serviceProvider = services.BuildServiceProvider();

        // Set the Internals.ServiceProvider so that DbSetObserveExtensions can access it
        Internals.ServiceProvider = _serviceProvider;

        _entityChangeTracker = _serviceProvider.GetRequiredService<IEntityChangeTracker>();
        _logger = _serviceProvider.GetRequiredService<ILogger<a_db_set_observe_context>>();

        // Get the DbContext from DI to ensure it's set up correctly
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        dbContext.Database.EnsureCreated();

        // Create the test DbContext for direct use in tests
        var interceptorLogger = _serviceProvider.GetRequiredService<ILogger<ObserveInterceptor>>();
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new ObserveInterceptor(_entityChangeTracker, interceptorLogger), _auxiliaryCountInterceptor, _queryFailureInterceptor, _slowQueryInterceptor)
            .Options;

        _dbContext = new TestDbContext(options);
    }

    void Cleanup()
    {
        _dbContext?.Dispose();

        if (_connection is not null)
        {
            _connection.Close();
            _connection.Dispose();
        }
    }

    /// <summary>
    /// Sets the paging for the query context.
    /// </summary>
    /// <param name="paging">The paging settings.</param>
    protected void SetPaging(Paging paging)
    {
        _queryContext = new QueryContext("[Test]", CorrelationId.New(), paging, Sorting.None);
    }

    /// <summary>
    /// Seeds the test database with entities.
    /// </summary>
    /// <param name="entities">Entities to seed.</param>
    protected void SeedTestData(params TestEntity[] entities)
    {
        _dbContext.TestEntities.AddRange(entities);
        _dbContext.SaveChanges();
    }

    /// <summary>
    /// Inserts entities using a separate DbContext instance (simulates separate process within same application).
    /// This triggers change notifications via the ObserveInterceptor.
    /// </summary>
    /// <param name="entities">Entities to insert.</param>
    protected void InsertDirectlyIntoDatabase(params TestEntity[] entities)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        dbContext.TestEntities.AddRange(entities);
        dbContext.SaveChanges();
    }

    /// <summary>
    /// Updates an entity using a separate DbContext instance (simulates separate process within same application).
    /// This triggers change notifications via the ObserveInterceptor.
    /// </summary>
    /// <param name="id">Entity ID to update.</param>
    /// <param name="newName">New name value.</param>
    protected void UpdateDirectlyIntoDatabase(int id, string newName)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        var entity = dbContext.TestEntities.Find(id);
        if (entity is not null)
        {
            entity.Name = newName;
            dbContext.SaveChanges();
        }
    }

    /// <summary>
    /// Deletes an entity using a separate DbContext instance (simulates separate process within same application).
    /// This triggers change notifications via the ObserveInterceptor.
    /// </summary>
    /// <param name="id">Entity ID to delete.</param>
    protected void DeleteDirectlyFromDatabase(int id)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        var entity = dbContext.TestEntities.Find(id);
        if (entity is not null)
        {
            dbContext.TestEntities.Remove(entity);
            dbContext.SaveChanges();
        }
    }

    /// <summary>
    /// Logs information.
    /// </summary>
    /// <param name="message">Message to log.</param>
    protected void LogInfo(string message)
    {
        _logger.LogInformation(message);
    }
}
