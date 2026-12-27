// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reactive.Subjects;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Cratis.Arc.EntityFrameworkCore.Overlays;
using Cratis.Arc.Queries;
using Cratis.Strings;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Microsoft.EntityFrameworkCore;

/// <summary>
/// Extension methods for <see cref="DbSet{TEntity}"/> to support observation.
/// </summary>
public static class DbSetObserveExtensions
{
    /// <summary>
    /// Create an observable query that will observe the DbSet for changes matching the filter criteria.
    /// </summary>
    /// <param name="dbSet"><see cref="DbSet{TEntity}"/> to extend.</param>
    /// <param name="filter">Optional filter expression.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns><see cref="ISubject{T}"/> with a collection of the type for the DbSet.</returns>
    public static ISubject<IEnumerable<TEntity>> Observe<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class => dbSet.Observe(filter, false, configure);

    /// <summary>Observe matching entities without applying the client query context when requested.</summary>
    /// <param name="dbSet">The DbSet to observe.</param>
    /// <param name="filter">Optional filter expression.</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>The observable entities.</returns>
    public static ISubject<IEnumerable<TEntity>> Observe<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>>? filter,
        bool ignoreQueryContext,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class
    {
        filter ??= _ => true;
        return dbSet.ObserveCore(
            new ObservationRequest<TEntity>(filter, configure, ignoreQueryContext),
            entities => new BehaviorSubject<IEnumerable<TEntity>>(entities),
            (entities, totalItems, observable) => observable.OnNext(new ObservedEntities<TEntity>([.. entities], totalItems)));
    }

    /// <summary>
    /// Create an observable query for a <see cref="DbContext"/> that the application creates itself, one that is not registered in dependency injection.
    /// </summary>
    /// <param name="dbSet"><see cref="DbSet{TEntity}"/> to observe. Only its model and connection are read, so it can belong to a short-lived context.</param>
    /// <param name="createDbContext">Creates a fresh <see cref="DbContext"/>, with the connection to observe, for every re-query. It is disposed after the query.</param>
    /// <param name="filter">Optional filter expression.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns><see cref="ISubject{T}"/> with a collection of the type for the DbSet.</returns>
    /// <remarks>
    /// Observations of the same database share one listener connection.
    /// </remarks>
    public static ISubject<IEnumerable<TEntity>> ObserveUsing<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Func<DbContext> createDbContext,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null,
        bool ignoreQueryContext = false)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(createDbContext);
        filter ??= _ => true;
        return dbSet.ObserveCore(
            new ObservationRequest<TEntity>(filter, configure, ignoreQueryContext, createDbContext),
            entities => new BehaviorSubject<IEnumerable<TEntity>>(entities),
            (entities, totalItems, observable) => observable.OnNext(new ObservedEntities<TEntity>([.. entities], totalItems)));
    }

    /// <summary>Observe all entities with the query-context option before the optional configuration.</summary>
    /// <param name="dbSet">The DbSet to observe.</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>The observable entities.</returns>
    public static ISubject<IEnumerable<TEntity>> Observe<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        bool ignoreQueryContext,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class => dbSet.Observe(null, ignoreQueryContext, configure);

    /// <summary>
    /// Create an observable query that will observe the DbSet for changes matching the filter criteria.
    /// </summary>
    /// <param name="dbSet"><see cref="DbSet{TEntity}"/> to extend.</param>
    /// <param name="filter">Optional filter expression.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>
    /// An <see cref="ISubject{T}"/> with a single instance of the type; emits <see langword="default"/> when
    /// no entity matches — after the observed entity is deleted, after an update moves it out of the filter,
    /// or when the initial query finds none.
    /// </returns>
    public static ISubject<TEntity> ObserveSingle<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>>? filter = null,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class => dbSet.ObserveSingle(filter, false, configure);

    /// <summary>Observe one matching entity without applying the client query context when requested.</summary>
    /// <param name="dbSet">The DbSet to observe.</param>
    /// <param name="filter">Optional filter expression.</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>The observable entity.</returns>
    public static ISubject<TEntity> ObserveSingle<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>>? filter,
        bool ignoreQueryContext,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class
    {
        filter ??= _ => true;
        return dbSet.ObserveSingleCore(filter, configure, ignoreQueryContext);
    }

    /// <summary>Observe one entity with the query-context option before the optional configuration.</summary>
    /// <param name="dbSet">The DbSet to observe.</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>The observable entity.</returns>
    public static ISubject<TEntity> ObserveSingle<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        bool ignoreQueryContext,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class => dbSet.ObserveSingle(null, ignoreQueryContext, configure);

    /// <summary>
    /// Create an observable query that will observe a single entity based on Id in the DbSet for changes.
    /// </summary>
    /// <param name="dbSet"><see cref="DbSet{TEntity}"/> to extend.</param>
    /// <param name="id">The identifier of the entity to observe.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <typeparam name="TId">Type of id - key.</typeparam>
    /// <returns>
    /// An <see cref="ISubject{T}"/> with an instance of the type; emits <see langword="default"/> when no
    /// entity matches — after the observed entity is deleted, or when the initial query finds none.
    /// </returns>
    /// <exception cref="InvalidOperationException">The exception that is thrown when the entity type does not have an Id property.</exception>
    public static ISubject<TEntity> ObserveById<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity, TId>(
        this DbSet<TEntity> dbSet,
        TId id,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class => dbSet.ObserveById(id, false, configure);

    /// <summary>Observe an entity by Id without applying the client query context when requested.</summary>
    /// <param name="dbSet">The DbSet to observe.</param>
    /// <param name="id">The identifier of the entity to observe.</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <typeparam name="TId">Type of id - key.</typeparam>
    /// <returns>The observable entity.</returns>
    /// <exception cref="InvalidOperationException">The exception that is thrown when the entity type does not have an Id property.</exception>
    public static ISubject<TEntity> ObserveById<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity, TId>(
        this DbSet<TEntity> dbSet,
        TId id,
        bool ignoreQueryContext,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure = null)
        where TEntity : class
    {
        var parameter = Expression.Parameter(typeof(TEntity), "e");
        var idProperty = GetClrIdProperty(dbSet.EntityType) ?? GetIdProperty(dbSet);
        var property = Expression.Call(typeof(EF), nameof(EF.Property), [idProperty.ClrType], parameter, Expression.Constant(idProperty.Name));
        var constant = Expression.Constant(id, typeof(TId));
        var equals = Expression.Equal(property, constant);
        var lambda = Expression.Lambda<Func<TEntity, bool>>(equals, parameter);

        return dbSet.ObserveSingleCore(lambda, configure, ignoreQueryContext);
    }

    /// <summary>
    /// Sorts a query without closing a generic method through reflection over dynamic code.
    /// </summary>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    /// <param name="query">The <see cref="IQueryable{T}"/> to sort.</param>
    /// <param name="propertyAccess">The <see cref="Expression"/> reading the property to sort on.</param>
    /// <param name="parameter">The <see cref="ParameterExpression"/> of the entity.</param>
    /// <param name="direction">The <see cref="SortDirection"/>.</param>
    /// <returns>The sorted <see cref="IQueryable{T}"/>.</returns>
    /// <exception cref="MissingQueryableSortKey">Thrown when the property type is not registered and cannot be closed without dynamic code.</exception>
    /// <exception cref="TargetInvocationException">Thrown when building the sort fails, with the failure as inner exception.</exception>
    internal static IQueryable<TEntity> OrderByWithoutDynamicCode<TEntity>(IQueryable<TEntity> query, Expression propertyAccess, ParameterExpression parameter, SortDirection direction)
        where TEntity : class
    {
        var keyType = QueryableKeyTypes.For(typeof(TEntity), propertyAccess.Type);

        try
        {
            return keyType.OrderBy(query, propertyAccess, parameter, direction);
        }
        catch (Exception ex)
        {
            // Reproduces the exception that invoking the sort through reflection throws, so callers see the same type and message.
            throw new TargetInvocationException(ex);
        }
    }

    /// <summary>
    /// Observes a single entity matching a filter, backed by the shared observation pipeline.
    /// </summary>
    /// <param name="dbSet"><see cref="DbSet{TEntity}"/> to extend.</param>
    /// <param name="filter">The filter identifying the observed entity.</param>
    /// <param name="configure">Optional function to configure the query (e.g., adding includes).</param>
    /// <param name="ignoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <typeparam name="TEntity">Type of entity in the DbSet.</typeparam>
    /// <returns>An <see cref="ISubject{T}"/> with a single instance of the type.</returns>
    /// <remarks>
    /// The single-entity observable emits <see langword="default"/> when no entity matches — after a delete,
    /// after an update that moves the entity out of the filter, and when the initial query finds nothing —
    /// matching the MongoDB provider's <c>ObserveSingle</c> contract so the two do not diverge. The subject is
    /// always a <see cref="BehaviorSubject{T}"/>, seeded with <see langword="default"/> when the initial query
    /// finds nothing, so a subscriber attaching after the fact still replays the current "no such entity"
    /// state instead of receiving nothing until the next change.
    /// </remarks>
    static ISubject<TEntity> ObserveSingleCore<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>> filter,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? configure,
        bool ignoreQueryContext)
        where TEntity : class
    {
        return dbSet.ObserveCore(
            new ObservationRequest<TEntity>(filter, configure, ignoreQueryContext),
            entities => new BehaviorSubject<TEntity>(entities.FirstOrDefault()!),
            (entities, _, observable) => observable.OnNext(entities.FirstOrDefault()!));
    }

    static ISubject<TResult> ObserveCore<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity, TResult>(
        this DbSet<TEntity> dbSet,
        ObservationRequest<TEntity> request,
        Func<IEnumerable<TEntity>, ISubject<TResult>> createSubject,
        Action<IEnumerable<TEntity>, int?, ISubject<TResult>> onNext)
        where TEntity : class
    {
        var ignoreQueryContext = request.IgnoreQueryContext;
        var logger = Internals.ServiceProvider.GetRequiredService<ILogger<DbSetObserver>>();
        var changeTracker = Internals.ServiceProvider.GetRequiredService<IEntityChangeTracker>();
        var notifierFactory = Internals.ServiceProvider.GetRequiredService<IDatabaseChangeNotifierFactory>();
        var queryContextManager = Internals.ServiceProvider.GetRequiredService<IQueryContextManager>();
        var serviceScopeFactory = Internals.ServiceProvider.GetRequiredService<IServiceScopeFactory>();
        var queryContext = queryContextManager.Current;
        var observer = ObserverContext.Capture(Internals.ServiceProvider);
        var observationContext = ignoreQueryContext ? queryContext with { Paging = Paging.NotPaged, Sorting = Sorting.None } : queryContext;

        var idProperty = GetIdProperty(dbSet);
        var entities = new QueryContextAwareSet<TEntity>(observationContext, idProperty);

        // Get table name and schema for database notifications
        var entityType = dbSet.EntityType;
        var tableName = entityType.GetTableName() ?? typeof(TEntity).Name;
        var schemaName = entityType.GetSchema() ?? entityType.Model.GetDefaultSchema();

        // Get column names for SQL Server SqlDependency
        // SqlDependency monitors only the columns specified in the SELECT query
        var columnNames = entityType.GetProperties()
            .Where(p => !p.IsShadowProperty())
            .Select(p => p.GetColumnName())
            .Where(name => name is not null)
            .ToList();

        // Get database information from DbContext - do this ONCE and early
        var dbContext = dbSet.GetDbContext();
        var dbContextType = dbContext.GetType();
        var databaseType = dbContext.Database.GetDatabaseType();

        // Fail here when no provider is registered; creating the notifier below falls back to in-process changes instead.
        DatabaseProviders.For(databaseType);
        var connectionString = dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Connection string is not available from the DbContext.");

        logger.StartingObservation(typeof(TEntity).Name);

        // Perform initial query synchronously to determine if we have data
        // This ensures we create the correct type of subject (Behavior vs regular)
        var freshQuery = new FreshQuery<TEntity>
        {
            ScopeFactory = serviceScopeFactory,
            DbContextType = dbContextType,
            EntityType = entityType,
            Request = request,
            QueryContext = queryContext,
            ObservationContext = observationContext
        };

#pragma warning disable CA2000 // Dispose objects before losing scope
        var cancellationTokenSource = new CancellationTokenSource();
        var queryExecutionSemaphore = new SemaphoreSlim(1, 1);
#pragma warning restore CA2000 // Dispose objects before losing scope
        var cancellationToken = cancellationTokenSource.Token;

        // Listen for changes before the initial snapshot, so a commit that lands while the observation starts is never
        // missed. Until the observation is ready a change is only recorded, and the observation requeries once for it then.
        // 0 = starting, 1 = starting and a change arrived, 2 = ready.
        var startState = 0;
        Action? readyHandler = null;

        void OnChangeWhileStartingOrReady()
        {
            var current = Volatile.Read(ref startState);
            while (current != 2)
            {
                var observed = Interlocked.CompareExchange(ref startState, 1, current);
                if (observed == current)
                {
                    return;
                }

                current = observed;
            }

            Volatile.Read(ref readyHandler)?.Invoke();
        }

        // Subscribe to in-process changes (via SaveChanges interceptor)
        var tableKey = schemaName is not null ? $"{schemaName}.{tableName}" : tableName;
        var changeSubscription = changeTracker.RegisterCallback(tableKey, OnChangeWhileStartingOrReady);

        // Subscribe to database-level changes (cross-process notifications)
        // This is done SYNCHRONOUSLY to ensure SqlDependency is ready before the snapshot is read
        IDatabaseChangeNotifier? databaseNotifier = null;
        try
        {
            databaseNotifier = notifierFactory.Create(databaseType, connectionString);
            databaseNotifier.StartListening(tableName, schemaName, columnNames, OnChangeWhileStartingOrReady, cancellationToken).GetAwaiter().GetResult();
            logger.DatabaseNotifierStarted(typeof(TEntity).Name);
        }
        catch (Exception ex)
        {
            // Log but don't fail - fall back to in-process only
            logger.DatabaseNotifierFailed(typeof(TEntity).Name, ex);
        }

        // In a rehearsal or branch the query reads the tables of its layers too, so a change to any of them is a change.
        var layerNotifiers = new List<IDatabaseChangeNotifier>();
        foreach (var suffix in observer.Overlay.Suffixes)
        {
            try
            {
                var layerNotifier = notifierFactory.Create(databaseType, connectionString);
                layerNotifiers.Add(layerNotifier);
                layerNotifier.StartListening(OverlayTableNames.For(tableName, suffix, databaseType), schemaName, columnNames, OnChangeWhileStartingOrReady, cancellationToken).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                logger.DatabaseNotifierFailed(typeof(TEntity).Name, ex);
            }
        }

        ISubject<TResult> subject;
        try
        {
            var (page, totalItems) = freshQuery.Execute();
            entities.InitializeWithEntities(page);
            subject = createSubject(entities);
            onNext(entities, totalItems, subject);
        }
        catch
        {
            changeSubscription.Dispose();
            DisposeNotifiers();
            cancellationTokenSource.Cancel();
            cancellationTokenSource.Dispose();
            throw;
        }

        var faulted = 0;
        var stopping = 0;

        // 0 = idle, 1 = a requery is running, 2 = a requery is running and another change arrived meanwhile.
        var requeryState = 0;

        bool IsStopped() => cancellationToken.IsCancellationRequested || Volatile.Read(ref faulted) == 1 || Volatile.Read(ref stopping) == 1;

        // Common callback for both in-process and database-level changes. Only the caller whose CAS transitions
        // requeryState from idle to running acquires the semaphore and requeries; every other concurrent caller
        // just marks "pending" and returns, so a change that arrives while a requery is already running is never
        // dropped - the running requery loops once more for it instead of ending.
        void OnChangeDetected()
        {
            if (IsStopped() || !TryStartRequerying())
            {
                return;
            }

            // The notifying thread (a SaveChanges, the database listener or the debouncer timer) runs its own re-query,
            // so a save returns after the observers have seen it and the re-query never overlaps the writer's next use of
            // a shared connection. Changes that arrive meanwhile are drained on the thread pool, so the notifying thread
            // is never held for longer than that one re-query however many changes keep arriving.
            Drain(untilIdle: false);
        }

        void Drain(bool untilIdle)
        {
            Exception? failure;
            bool morePending;
            queryExecutionSemaphore.Wait();
            try
            {
                (failure, morePending) = RunRequeries(untilIdle);
            }
            finally
            {
                queryExecutionSemaphore.Release();
            }

            // Fault outside the semaphore: ending the observation runs Cleanup, which waits for it.
            if (failure is not null)
            {
                FaultSubject<TEntity, TResult>(subject, cancellationTokenSource, logger, failure);
                return;
            }

            // requeryState stays "running" while the rest is queued, so further changes only mark it pending. The
            // execution context is deliberately not flowed: Requery restores the subscriber's context itself.
            if (morePending)
            {
                ThreadPool.UnsafeQueueUserWorkItem(_ => Drain(untilIdle: true), null);
            }
        }

        bool TryStartRequerying()
        {
            var current = Volatile.Read(ref requeryState);
            while (true)
            {
                var next = current == 0 ? 1 : 2;
                var observed = Interlocked.CompareExchange(ref requeryState, next, current);
                if (observed == current)
                {
                    return current == 0;
                }

                current = observed;
            }
        }

        (Exception? Failure, bool MorePending) RunRequeries(bool untilIdle)
        {
            while (true)
            {
                if (IsStopped())
                {
                    logger.SkippingQueryAfterStop(typeof(TEntity).Name);
                    Volatile.Write(ref requeryState, 0);
                    return (null, false);
                }

                var failure = Requery();
                if (failure is not null)
                {
                    Volatile.Write(ref requeryState, 0);
                    return (failure, false);
                }

                // Idle unless another change arrived while this requery ran; that leaves requeryState at 2,
                // so the CAS below fails and another requery runs for it instead of going idle.
                if (Interlocked.CompareExchange(ref requeryState, 0, 1) == 1)
                {
                    return (null, false);
                }

                Volatile.Write(ref requeryState, 1);
                if (!untilIdle)
                {
                    return (null, true);
                }
            }
        }

        Exception? Requery()
        {
            try
            {
                logger.ChangeDetectedRequerying(typeof(TEntity).Name);
                int? totalItems;

                // The callback runs on the writer's or notifier's flow, so restore the subscriber's context
                // before resolving the fresh DbContext.
                using (observer.Begin())
                {
                    (var page, totalItems) = freshQuery.Execute();
                    entities.ReinitializeWithEntities(page);
                }

                onNext(entities, totalItems, subject);
                return null;
            }
            catch (Exception ex)
            {
                logger.UnexpectedError(typeof(TEntity).Name, ex);

                // A failure during teardown is expected and stays quiet; anything else must fault the observable.
                if (cancellationToken.IsCancellationRequested || ex is OperationCanceledException or ObjectDisposedException)
                {
                    return null;
                }

                // Terminal while still holding the semaphore, so no later change can emit after the error.
                Volatile.Write(ref faulted, 1);
                return ex;
            }
        }

        // Ready: from here every change requeries directly. A change recorded while starting may not be in the snapshot,
        // so requery once for it; off this thread so Observe does not wait for it.
        Volatile.Write(ref readyHandler, OnChangeDetected);
        if (Interlocked.Exchange(ref startState, 2) == 1)
        {
            _ = Task.Run(OnChangeDetected, CancellationToken.None);
        }

        // Subscribe to subject completion for cleanup
        _ = subject.Subscribe(_ => { }, _ => { }, Cleanup);

        // Start background task to keep the observation alive
        _ = Task.Run(() => WatchUntilCancelled<TEntity>(logger, Cleanup, cancellationToken));

        logger.ObservationWatchingForChanges(typeof(TEntity).Name);

        return subject;

        void Cleanup()
        {
            // The first caller owns cleanup: completing the subject and cancelling both lead back here, possibly
            // concurrently or re-entrantly. A running drain also sees the flag at its next loop check and releases
            // the semaphore instead of requerying for as long as changes keep arriving, which would block this wait forever.
            if (Interlocked.Exchange(ref stopping, 1) == 1)
            {
                return;
            }

            logger.CleaningUp();

            // Acquire the semaphore to ensure no queries are running
            // This will block until any in-flight query completes
            queryExecutionSemaphore.Wait();
            try
            {
                changeSubscription.Dispose();
                DisposeNotifiers();
                cancellationTokenSource?.Cancel();
                cancellationTokenSource?.Dispose();
                subject?.OnCompleted();
                logger.ObservationCompleted(typeof(TEntity).Name);
            }
            finally
            {
                // Never dispose the semaphore: a caller can still be blocked in queryExecutionSemaphore.Wait()
                // in OnChangeDetected, racing to acquire it right as this release lets it through, and a disposed
                // semaphore would throw ObjectDisposedException into that legitimate waiter.
                queryExecutionSemaphore.Release();
            }
        }

        void DisposeNotifiers()
        {
            foreach (var notifier in layerNotifiers.Append(databaseNotifier).OfType<IDatabaseChangeNotifier>())
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await notifier.DisposeAsync();
                    }
                    catch
                    {
                        // Ignore cleanup errors
                    }
                });
            }
        }
    }

    static void FaultSubject<TEntity, TResult>(ISubject<TResult> subject, CancellationTokenSource cancellationTokenSource, ILogger<DbSetObserver> logger, Exception exception)
    {
        try
        {
            subject.OnError(exception);
        }
        catch (Exception ex)
        {
            // A throwing observer must never reach the SaveChanges caller.
            logger.UnexpectedError(typeof(TEntity).Name, ex);
        }
        finally
        {
            try
            {
                // Cancelling ends Watch, which runs Cleanup; later change notifications are ignored.
                cancellationTokenSource.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Cleanup already ran.
            }
        }
    }

    static async Task WatchUntilCancelled<TEntity>(ILogger<DbSetObserver> logger, Action cleanup, CancellationToken cancellationToken)
    {
        try
        {
            // Keep the task alive until cancelled
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (ObjectDisposedException)
        {
            logger.ObjectDisposed();
        }
        catch (OperationCanceledException)
        {
            logger.OperationCancelled();
        }
        catch (Exception ex)
        {
            logger.UnexpectedError(typeof(TEntity).Name, ex);
        }
        finally
        {
            logger.WatchTaskEnding(typeof(TEntity).Name);
            cleanup();
        }
    }

    static IProperty GetIdProperty<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(DbSet<TEntity> dbSet)
        where TEntity : class
    {
        var entityType = dbSet.EntityType;
        var primaryKey = entityType.FindPrimaryKey();
        var keyProperty = primaryKey?.Properties.Count == 1 ? primaryKey.Properties[0] : null;
        var idProperty = keyProperty?.IsShadowProperty() == false
            ? keyProperty
            : GetClrIdProperty(entityType) ?? keyProperty
                ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} does not have an Id property");

        if (idProperty.IsShadowProperty())
        {
            throw new InvalidOperationException($"Entity type {entityType.Name} has a shadow-property key '{idProperty.Name}' that cannot be observed");
        }

        return idProperty;
    }

    static IProperty? GetClrIdProperty(IEntityType entityType)
    {
        var property = entityType.FindProperty("Id");
        return property?.PropertyInfo?.GetMethod?.IsPublic == true ? property : null;
    }

    static IQueryable<TEntity> BuildQuery<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(IQueryable<TEntity> query, QueryContext queryContext, IEntityType entityType)
        where TEntity : class
    {
        query = AddSorting(query, queryContext, entityType);
        query = AddPaging(query, queryContext);
        return query;
    }

    static IQueryable<TEntity> AddPaging<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(IQueryable<TEntity> query, QueryContext queryContext)
        where TEntity : class
    {
        if (queryContext.Paging.IsPaged)
        {
            query = query
                .Skip(queryContext.Paging.Skip)
                .Take(queryContext.Paging.Size);
        }

        return query;
    }

    static IQueryable<TEntity> AddSorting<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(IQueryable<TEntity> query, QueryContext queryContext, IEntityType entityType)
        where TEntity : class
    {
        if (queryContext.Sorting != Sorting.None)
        {
            var fieldName = queryContext.Sorting.Field.Value.ToPascalCase();
            var property = typeof(TEntity).GetProperty(fieldName, BindingFlags.Instance | BindingFlags.Public);
            var indexerProperty = property is null ? entityType.FindProperty(fieldName) : null;
            if (property is not null || indexerProperty?.IsIndexerProperty() == true)
            {
                var parameter = Expression.Parameter(typeof(TEntity), "x");
                var propertyAccess = property is not null
                    ? (Expression)Expression.Property(parameter, property)
                    : Expression.Call(typeof(EF), nameof(EF.Property), [indexerProperty!.ClrType], parameter, Expression.Constant(indexerProperty.Name));
                query = ApplyOrder(query, propertyAccess, parameter, queryContext.Sorting.Direction);
            }
        }

        return query;
    }

    static IQueryable<TEntity> ApplyOrder<TEntity>(IQueryable<TEntity> query, Expression propertyAccess, ParameterExpression parameter, SortDirection direction)
        where TEntity : class
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            return OrderByWithoutDynamicCode(query, propertyAccess, parameter, direction);
        }

        return OrderByThroughReflection(query, propertyAccess, parameter, direction);
    }

    [RequiresDynamicCode("Closes Queryable.OrderBy over a property type only known at runtime.")]
    static IQueryable<TEntity> OrderByThroughReflection<TEntity>(IQueryable<TEntity> query, Expression propertyAccess, ParameterExpression parameter, SortDirection direction)
        where TEntity : class
    {
        var lambda = Expression.Lambda(propertyAccess, parameter);

        var methodName = direction == SortDirection.Ascending
            ? "OrderBy"
            : "OrderByDescending";

        var orderByMethod = typeof(Queryable)
            .GetMethods()
            .First(m => m.Name == methodName && m.GetParameters().Length == 2)
            .MakeGenericMethod(typeof(TEntity), propertyAccess.Type);

        return (IQueryable<TEntity>)orderByMethod.Invoke(null, [query, lambda])!;
    }

    static DbContext GetDbContext<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(this DbSet<TEntity> dbSet)
        where TEntity : class
    {
        // Use IInfrastructure to get the service provider from DbSet
        var infrastructure = dbSet as IInfrastructure<IServiceProvider>;
        var serviceProvider = infrastructure?.Instance
            ?? throw new InvalidOperationException("Unable to get service provider from DbSet");

        return serviceProvider.GetRequiredService<ICurrentDbContext>().Context;
    }

    static IQueryable<TEntity> ApplyConfigure<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>(DbSet<TEntity> dbSet, Func<DbSet<TEntity>, IQueryable<TEntity>>? configure)
        where TEntity : class =>
        configure is not null ? configure(dbSet) : dbSet;

    /// <summary>
    /// The caller's filter, query configuration and query-context option for one observation.
    /// </summary>
    /// <typeparam name="TEntity">Type of entity observed.</typeparam>
    /// <param name="Filter">The filter expression.</param>
    /// <param name="Configure">Optional function to configure the query.</param>
    /// <param name="IgnoreQueryContext">Whether to ignore client paging, sorting, and total count updates.</param>
    /// <param name="ContextFactory">Optional factory creating a fresh DbContext for each re-query, instead of resolving one from dependency injection.</param>
    internal sealed record ObservationRequest<TEntity>(
        Expression<Func<TEntity, bool>> Filter,
        Func<DbSet<TEntity>, IQueryable<TEntity>>? Configure,
        bool IgnoreQueryContext,
        Func<DbContext>? ContextFactory = null)
        where TEntity : class;

    /// <summary>
    /// Runs the observation's query against a fresh DbContext scope.
    /// </summary>
    /// <typeparam name="TEntity">Type of entity observed.</typeparam>
    internal sealed class FreshQuery<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity>
        where TEntity : class
    {
        /// <summary>Gets the factory for the fresh scope.</summary>
        public required IServiceScopeFactory ScopeFactory { get; init; }

        /// <summary>Gets the type of the DbContext to resolve.</summary>
        public required Type DbContextType { get; init; }

        /// <summary>Gets the observed entity type.</summary>
        public required IEntityType EntityType { get; init; }

        /// <summary>Gets the observation request.</summary>
        public required ObservationRequest<TEntity> Request { get; init; }

        /// <summary>Gets the client query context that receives the total count.</summary>
        public required QueryContext QueryContext { get; init; }

        /// <summary>Gets the query context applied for sorting and paging.</summary>
        public required QueryContext ObservationContext { get; init; }

        /// <summary>Executes the query in a fresh scope.</summary>
        /// <returns>The matching entities, and the total counted for them unless the query context is ignored.</returns>
        public (List<TEntity> Entities, int? TotalItems) Execute()
        {
            using var scope = Request.ContextFactory is null ? ScopeFactory.CreateScope() : null;
            var freshDbContext = Request.ContextFactory is { } factory
                ? factory()
                : (DbContext)scope!.ServiceProvider.GetRequiredService(DbContextType);
            try
            {
                return Execute(freshDbContext);
            }
            finally
            {
                if (Request.ContextFactory is not null)
                {
                    freshDbContext.Dispose();
                }
            }
        }

        (List<TEntity> Entities, int? TotalItems) Execute(DbContext freshDbContext)
        {
            var freshDbSet = EntityType.HasSharedClrType ? freshDbContext.Set<TEntity>(EntityType.Name) : freshDbContext.Set<TEntity>();
            var baseQuery = ApplyConfigure(freshDbSet, Request.Configure).Where(Request.Filter);
            int? totalItems = null;
            if (!Request.IgnoreQueryContext)
            {
                totalItems = baseQuery.Count();
                QueryContext.PublishObservedTotal(totalItems.Value);
            }

            return (BuildQuery(baseQuery, ObservationContext, EntityType).ToList(), totalItems);
        }
    }

    /// <summary>
    /// Internal class used as an identifying type for logging purpose.
    /// </summary>
#pragma warning disable MA0036 // Make class static - Used as a type argument for logging
    internal sealed class DbSetObserver;
#pragma warning restore MA0036
}
