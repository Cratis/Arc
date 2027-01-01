// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Arc.Http;
using Cratis.Arc.Identity.Callers;
using Cratis.DependencyInjection;
using Cratis.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries;

/// <summary>
/// Represents an implementation of <see cref="IObservableQueryDemultiplexer"/> providing composite observable
/// query streaming over a fixed WebSocket endpoint (<c>/.cratis/queries/ws</c>) and a fixed
/// Server-Sent Events endpoint (<c>/.cratis/queries/sse</c>).
/// </summary>
/// <remarks>
/// <para>
/// Authorization is honored for every subscription through the query pipeline filters. If the
/// current user is not authorized to perform a query, an
/// <see cref="ObservableQueryHubMessageType.Unauthorized"/> message is sent instead of data.
/// </para>
/// <para>
/// Both transports support multiple concurrent subscriptions over a single connection.
/// The WebSocket transport uses bidirectional frames; the SSE transport uses separate POST
/// endpoints for subscribe/unsubscribe, correlated via a server-assigned connection identifier.
/// </para>
/// <para>
/// Because the SSE transport spreads one connection across several HTTP requests, the caller that opened the
/// stream is captured as an <see cref="ObservableQueryCaller"/> and every subscribe and unsubscribe is checked
/// against it. A control request from a different caller is answered with 404, identically to one naming a
/// connection that does not exist, so a connection identifier on its own grants nothing.
/// </para>
/// <para>
/// Each subject-backed subscription gets its own <see cref="IServiceScope"/>, created at subscribe time from
/// <paramref name="serviceProvider"/> and disposed when the subscription ends. Chronicle's client services are
/// registered scoped, resolving the current tenant's namespace the first time they are used within a scope and
/// caching it for the scope's lifetime — resolving them from the root container instead would cache whichever
/// tenant asked first and reuse it for every subscription thereafter. Emissions arrive on the subject's own
/// producer thread, where the AsyncLocal tenant context does not flow, so <see cref="IHttpRequestContextAccessor.Current"/>
/// is restored to the subscribing connection immediately before each interception call.
/// </para>
/// <para>
/// The subscription-time authorization verdict gates <em>obtaining</em> the stream, not the stream itself. An
/// application that needs the verdict re-checked while a subscription is running implements an
/// <see cref="IGuardObservableQueryEmission"/>; it is then consulted for every emission, and can withhold a single
/// emission or terminate the subscription. With no guard implemented nothing is dispatched and emissions take exactly
/// the path they always did.
/// </para>
/// </remarks>
/// <param name="queryPipeline">The <see cref="IQueryPipeline"/> used to perform and authorize queries.</param>
/// <param name="queryContextManager">The <see cref="IQueryContextManager"/> for managing query contexts.</param>
/// <param name="httpRequestContextAccessor">The <see cref="IHttpRequestContextAccessor"/> used to propagate the caller's identity into the authorization pipeline, and restored around each emission so tenant resolution sees the subscribing connection.</param>
/// <param name="hostApplicationLifetime">The <see cref="IHostApplicationLifetime"/> used to cancel connections on shutdown.</param>
/// <param name="readModelInterceptors">The <see cref="IReadModelInterceptors"/> used to intercept (e.g. decrypt compliance/PII properties on) each emitted read model before it is sent to the client.</param>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used to create a per-subscription <see cref="IServiceScope"/> for resolving interceptors — see remarks.</param>
/// <param name="arcOptions">The <see cref="ArcOptions"/> used for JSON serialization.</param>
/// <param name="healthTracker">The <see cref="IQueryHealthTracker"/> used to track subscription health.</param>
/// <param name="emissionGuards">The <see cref="IObservableQueryEmissionGuards"/> consulted per emission when an application opts in with an <see cref="IGuardObservableQueryEmission"/>.</param>
/// <param name="logger">The logger.</param>
[Singleton]
public partial class ObservableQueryDemultiplexer(
    IQueryPipeline queryPipeline,
    IQueryContextManager queryContextManager,
    IHttpRequestContextAccessor httpRequestContextAccessor,
    IHostApplicationLifetime hostApplicationLifetime,
    IReadModelInterceptors readModelInterceptors,
    IServiceProvider serviceProvider,
    IOptions<ArcOptions> arcOptions,
    IQueryHealthTracker healthTracker,
    IObservableQueryEmissionGuards emissionGuards,
    ILogger<ObservableQueryDemultiplexer> logger) : IObservableQueryDemultiplexer
{
    const int WebSocketBufferSize = 1024 * 4;
    const int MaxConcurrentSubscriptionsPerConnection = 8;

    readonly ConcurrentDictionary<string, SSEConnectionState> _sseConnections = new();
    readonly ConcurrentDictionary<FullyQualifiedQueryName, QueryAccess> _queryAccess = new();
    readonly ChangeSetComputor _changeSetComputor = new(arcOptions.Value.JsonSerializerOptions);
    int _nextConnectionId;

    /// <summary>
    /// Determines whether an exception must not be swallowed by subscription cleanup.
    /// </summary>
    /// <param name="exception">The exception to classify.</param>
    /// <returns>Whether the exception is fatal.</returns>
    internal static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or
            StackOverflowException or
            AccessViolationException or
            AppDomainUnloadedException or
            BadImageFormatException or
            CannotUnloadAppDomainException or
            InvalidProgramException;

    /// <summary>
    /// Subscribes to a streaming query result — an <see cref="ISubject{T}"/> or an <see cref="IAsyncEnumerable{T}"/>
    /// — and returns a disposable that tears the subscription down.
    /// </summary>
    /// <param name="subscription">The <see cref="ObservableQuerySubscriptionContext"/> describing the subscription.</param>
    /// <param name="streamingData">The streaming result to subscribe to.</param>
    /// <returns>An <see cref="IDisposable"/> that stops the subscription, or null when the data is not streamable.</returns>
    internal IDisposable? SubscribeToStreamingData(ObservableQuerySubscriptionContext subscription, object streamingData)
    {
        var type = streamingData.GetType();

        if (type.ImplementsOpenGeneric(typeof(ISubject<>)))
        {
            return SubscribeToSubject(subscription, streamingData, type);
        }

        if (type.ImplementsOpenGeneric(typeof(IAsyncEnumerable<>)))
        {
            var lifetime = new StreamingQuerySubscription(subscription.Token, logger.SubscriptionCleanupFailed);
            var guardScope = CreateEmissionScope(lifetime);

            if (lifetime.TryEnter())
            {
                _ = RunStream();
            }

            return lifetime;

            async Task RunStream()
            {
                try
                {
                    await StreamAsyncEnumerable(
                        subscription with { Token = lifetime.Token },
                        streamingData,
                        type,
                        guardScope?.ServiceProvider);
                }
                finally
                {
                    try
                    {
                        subscription.OnCompleted();
                    }
                    finally
                    {
                        lifetime.Exit();
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Subscribes a connection to a subject of a known element type.
    /// </summary>
    /// <typeparam name="T">The element type of the subject.</typeparam>
    /// <param name="subscription">The <see cref="ObservableQuerySubscriptionContext"/> describing the subscription.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="enumerableItemType">The item type when <typeparamref name="T"/> is or implements <see cref="IEnumerable{T}"/>; otherwise <see langword="null"/>.</param>
    /// <returns>The subscription.</returns>
    /// <remarks>Called by <see cref="ObservableQueryElementOperationsFor{TElement}"/> once the element type is known.</remarks>
    internal IDisposable SubscribeToTypedSubject<T>(
        ObservableQuerySubscriptionContext subscription,
        ISubject<T> subject,
        Type? enumerableItemType) =>
        SubscribeToSubjectOfType(subscription, subject, enumerableItemType);

    /// <summary>
    /// Streams an async enumerable of a known element type to a connection.
    /// </summary>
    /// <typeparam name="T">The element type of the async enumerable.</typeparam>
    /// <param name="subscription">The <see cref="ObservableQuerySubscriptionContext"/> describing the stream.</param>
    /// <param name="enumerable">The async enumerable.</param>
    /// <param name="guardServiceProvider">The <see cref="IServiceProvider"/> for emission guards, if any are registered.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Called by <see cref="ObservableQueryElementOperationsFor{TElement}"/> once the element type is known.</remarks>
    internal Task StreamTypedAsyncEnumerable<T>(
        ObservableQuerySubscriptionContext subscription,
        IAsyncEnumerable<T> enumerable,
        IServiceProvider? guardServiceProvider) =>
        StreamAsyncEnumerableOfType(subscription, enumerable, guardServiceProvider);

    static bool IsDisconnect(Exception exception, CancellationToken token) =>
        token.IsCancellationRequested &&
        exception is OperationCanceledException or IOException or ObjectDisposedException;

    ObservableQuerySubscriptionOperation? ReserveSubscription(
        ObservableQuerySubscriptionStates subscriptions,
        string queryId,
        long? revision,
        CancellationToken connectionToken) =>
        subscriptions.TrySubscribe(queryId, revision, connectionToken);

    bool IsCurrent(
        ObservableQuerySubscriptionStates subscriptions,
        string queryId,
        ObservableQuerySubscriptionOperation operation) =>
        subscriptions.IsCurrent(queryId, operation);

    void TerminateSubscription(
        ObservableQuerySubscriptionStates subscriptions,
        string queryId,
        ObservableQuerySubscriptionOperation operation) =>
        subscriptions.Terminate(queryId, operation);

    IServiceScope? CreateEmissionScope(StreamingQuerySubscription lifetime)
    {
        // Interceptors also resolve scoped collaborators, even if no emission guards are installed.
        var ownedScope = (IServiceScope?)serviceProvider.CreateScope();
        try
        {
            lifetime.AddResource(ownedScope);
            var guardScope = ownedScope;
            ownedScope = null;
            return guardScope;
        }
        finally
        {
            ownedScope?.Dispose();
        }
    }

    IDisposable SubscribeToSubject(ObservableQuerySubscriptionContext subscription, object subject, Type subjectType)
    {
        var elementType = ObservableQueryElementOperations.FindElementType(subjectType, typeof(ISubject<>))!;
        return ObservableQueryElementOperations.For(elementType).SubscribeToSubject(this, subscription, subject);
    }

    StreamingQuerySubscription SubscribeToSubjectOfType<T>(
        ObservableQuerySubscriptionContext subscription,
        ISubject<T> subject,
        Type? enumerableItemType)
    {
        var (context, queryId, paging, transferMode, correlationId, identity, _, onError, onGuardTermination, onCompleted, authorizedQueryContext, token) = subscription;

        // The pipeline's context survives its AsyncLocal boundary. Keep the instance so provider updates to
        // TotalItems remain visible on later emissions; custom pipelines can still use the ambient context.
        var subscriptionQueryContext = authorizedQueryContext ?? queryContextManager.Current;
        var reportsPaging = ObservableQueryPaging.ReportsPaging(typeof(T));
        var fallbackPaging = reportsPaging ? paging : PagingInfo.NotPaged;
        var pagingQueryContext = reportsPaging && subscriptionQueryContext != QueryContext.NotSet ? subscriptionQueryContext : null;
        var state = new SubjectEmissionState
        {
            QueryId = queryId,
            Identity = identity,
            CorrelationId = correlationId,
            EnumerableItemType = enumerableItemType,
            TransferMode = transferMode,
            SubscriptionQueryContext = subscriptionQueryContext
        };

        // Interception (compliance/PII release) is asynchronous. Emissions are serialized through this gate so
        // the per-emission interception and the ChangeSet's previous/current item bookkeeping stay ordered even
        // when the underlying subject delivers the next value before the previous one has finished interception.
        var emissionGate = new SemaphoreSlim(1, 1);

        var interceptionScope = serviceProvider.CreateScope();
        var lifetime = new StreamingQuerySubscription(token, logger.SubscriptionCleanupFailed);
        var backlogCapacity = arcOptions.Value.Query.MaxQueuedEmissionsPerSubscription;
        var backlog = new EmissionBacklog(backlogCapacity);
        var admissionLock = new Lock();
        var admissionClosed = false;
        TaskCompletionSource? emissionsDrained = null;
        AddOwnedResources(lifetime, emissionGate, interceptionScope);

        var subscriptionToken = lifetime.Token;
        try
        {
            // BehaviorSubject can replay synchronously from inside Subscribe. The lifetime therefore exists before
            // observer attachment, and SetProducer disposes an observer whose replay terminated the operation.

            // Rx observers are Action<T> delegates, so async void is the only way to await inside them; exceptions are handled in the callbacks.
#pragma warning disable MA0147
            lifetime.SetProducer(subject.Subscribe(OnEmission, OnSubscriptionEnded, () => OnSubscriptionEnded(null)));
#pragma warning restore MA0147
        }
        catch
        {
            lifetime.Dispose();
            throw;
        }

        return lifetime;

        // This is an async void callback invoked by the subject on a background (ThreadPool) thread. Any
        // exception that escapes it is unobserved and terminates the whole process. The connection's
        // per-subscription resources (the emission gate, the write lock and the linked cancellation source)
        // are disposed the moment the client disconnects, and an emission already in flight then races against
        // that disposal — touching a disposed SemaphoreSlim or CancellationTokenSource throws
        // ObjectDisposedException. The entire body is therefore wrapped so that nothing can propagate: the
        // expected disconnect signals (cancellation, disposal, broken transport) become no-ops, and only a
        // genuine failure is surfaced to the subscriber.
        async void OnEmission(T data)
        {
            if (!lifetime.TryEnter())
            {
                return;
            }

            if (!TryAdmitEmission(out var overflowed))
            {
                lifetime.Exit();
                if (overflowed)
                {
                    TerminateOnBacklogOverflow();
                }

                return;
            }

            var gateAcquired = false;
            var previousContext = httpRequestContextAccessor.Current;
            try
            {
                var emissionPaging = pagingQueryContext is null ? fallbackPaging : ObservableQueryPaging.CaptureFor(data, pagingQueryContext);
                await emissionGate.WaitAsync(subscriptionToken);
                gateAcquired = true;
                await DeliverEmission(data, emissionPaging);
            }
            catch (Exception error) when (IsDisconnect(error, subscriptionToken))
            {
                logger.EmissionAfterDisconnect(queryId);
            }
            catch (Exception error) when (!IsFatal(error))
            {
                // The emission may have been lost before it was sent, so provider changes cannot bridge to the next one.
                state.PreviousEmissionWasSent = false;
                logger.SubscriptionError(queryId, error);
                if (await ReportErrorQuietly(subscription, error, subscriptionToken))
                {
                    logger.EmissionAfterDisconnect(queryId);
                }
            }
            finally
            {
                httpRequestContextAccessor.Current = previousContext;
                if (gateAcquired)
                {
                    emissionGate.Release();
                }

                lock (admissionLock)
                {
                    backlog.Release();
                    if (backlog.Pending == 0)
                    {
                        emissionsDrained?.TrySetResult();
                    }
                }

                lifetime.Exit();
            }
        }

        bool TryAdmitEmission(out bool overflowed)
        {
            lock (admissionLock)
            {
                if (admissionClosed)
                {
                    overflowed = false;
                    return false;
                }

                // Overflow owns termination once it wins admission, even if the subject ends concurrently.
                overflowed = !backlog.TryAdmit();
                admissionClosed = overflowed;
                return !overflowed;
            }
        }

        bool TryCloseAdmission(out Task pending)
        {
            lock (admissionLock)
            {
                if (admissionClosed)
                {
                    pending = Task.CompletedTask;
                    return false;
                }

                admissionClosed = true;

                // Count every admitted callback, including those not yet waiting on the emission gate.
                if (backlog.Pending > 0)
                {
                    emissionsDrained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                pending = emissionsDrained?.Task ?? Task.CompletedTask;
                return true;
            }
        }

        // The consumer cannot keep up: detach from the producer so nothing more queues, then tell the client why.
        // Delivering the terminal notice must not hold the producer or delay teardown of this subscription.
        void TerminateOnBacklogOverflow()
        {
            logger.EmissionBacklogExceeded(queryId, backlogCapacity);
            lifetime.Dispose();
            _ = NotifyOverflow();
        }

        async Task NotifyOverflow()
        {
            // Queue the notice while this operation is still current, then release it without waiting for the write.
            Task notice;
            try
            {
                const string message = "The subscription was closed because the client fell too far behind. Subscribe again to receive a fresh result.";
                notice = subscription.OnBacklogOverflow?.Invoke(message) ?? onError(queryId, message, token);
            }
            catch (Exception error) when (!IsFatal(error))
            {
                notice = Task.CompletedTask;
            }

            try
            {
                onCompleted();
                await notice;
            }
            catch (Exception error) when (!IsFatal(error))
            {
                logger.EmissionAfterDisconnect(queryId);
            }
        }

        async Task DeliverEmission(T data, PagingInfo emissionPaging)
        {
            // An emission that was already queued behind the gate when a guard terminated the subscription must
            // not still be written — the operation is ending.
            if (state.IsTerminated)
            {
                return;
            }

            // A successful gate wait does not prove the subscription is still open: the gate can be released at the
            // same moment the subscription is cancelled and admit a queued waiter. Never enter interceptors for it.
            subscriptionToken.ThrowIfCancellationRequested();

            // Restore the subscribing connection's context — this callback runs on the subject's own
            // producer thread, where the AsyncLocal tenant context set up when the subscription was
            // created does not flow (see the class remarks).
            using var emissionIdentity = ObservableEmissionIdentity.Begin(
                context, interceptionScope.ServiceProvider, identity.Principal ?? VerifiedCallerPrincipal.PrincipalFor(context), identity.AuthorizedTenant, accessor: httpRequestContextAccessor);
            var interceptedData = await readModelInterceptors.InterceptEmission(typeof(T), data, interceptionScope.ServiceProvider);
            subscriptionToken.ThrowIfCancellationRequested();

            var changes = ComputeEmissionChanges(state, data, interceptedData);
            var result = CreateSubjectResult(state, interceptedData, changes, emissionPaging);

            subscriptionToken.ThrowIfCancellationRequested();
            var request = emissionGuards.HasGuards
                ? new GuardRequest(state.QueryId, state.Identity, state.CorrelationId, interceptionScope.ServiceProvider, !state.HasDeliveredEmission)
                : (GuardRequest?)null;
            var (sent, outcome) = await SendEmissionFrame(subscription, result, request, subscriptionToken);
            state.PreviousEmissionWasSent = sent;
            if (!outcome.CanWrite)
            {
                outcome.CheckError?.Throw();
                var verdict = outcome.Refusal!.Value;
                state.IsTerminated = IsTerminalGuardVerdict(verdict);
                await ApplyGuardVerdict(verdict, queryId, onGuardTermination, subscriptionToken);
                return;
            }

            if (sent)
            {
                state.PreviousItems = changes.CurrentItems ?? state.PreviousItems;
                state.HasDeliveredEmission = true;
            }
        }

        async void OnSubscriptionEnded(Exception? error)
        {
            if (!lifetime.TryEnter())
            {
                return;
            }

            try
            {
                if (!TryCloseAdmission(out var pending))
                {
                    return;
                }

                await pending.WaitAsync(subscriptionToken);
                if (state.IsTerminated || subscriptionToken.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    if (error is not null)
                    {
                        await ReportSubscriptionError(error);
                    }
                }
                finally
                {
                    if (!subscriptionToken.IsCancellationRequested)
                    {
                        onCompleted();
                    }
                }
            }
            catch (Exception callbackError) when (IsDisconnect(callbackError, subscriptionToken))
            {
                logger.EmissionAfterDisconnect(queryId);
            }
            catch (Exception callbackError) when (!IsFatal(callbackError))
            {
                logger.SubscriptionError(queryId, callbackError);
            }
            finally
            {
                lifetime.Exit();
            }
        }

        async Task ReportSubscriptionError(Exception error)
        {
            using var emissionIdentity = ObservableEmissionIdentity.Begin(
                context, interceptionScope.ServiceProvider, identity.Principal ?? VerifiedCallerPrincipal.PrincipalFor(context), identity.AuthorizedTenant, accessor: httpRequestContextAccessor);
            subscriptionToken.ThrowIfCancellationRequested();
            logger.SubscriptionError(queryId, error);
            if (await ReportErrorQuietly(subscription, error, subscriptionToken))
            {
                logger.EmissionAfterDisconnect(queryId);
            }
        }
    }

    async Task StreamAsyncEnumerable(
        ObservableQuerySubscriptionContext subscription,
        object enumerable,
        Type enumerableType,
        IServiceProvider? guardServiceProvider)
    {
        var elementType = ObservableQueryElementOperations.FindElementType(enumerableType, typeof(IAsyncEnumerable<>))!;
        await ObservableQueryElementOperations.For(elementType).StreamAsyncEnumerable(this, subscription, enumerable, guardServiceProvider);
    }

    async Task StreamAsyncEnumerableOfType<T>(
        ObservableQuerySubscriptionContext subscription,
        IAsyncEnumerable<T> enumerable,
        IServiceProvider? guardServiceProvider)
    {
        var (context, queryId, paging, _, correlationId, identity, onNext, onError, onGuardTermination, _, _, token) = subscription;
        var hasDeliveredEmission = false;
        var previousContext = httpRequestContextAccessor.Current;

        try
        {
            var emissionServices = guardServiceProvider ?? serviceProvider;
            using var emissionIdentity = BeginEnumerableEmissionIdentity(context, identity, emissionServices);
            await foreach (var item in enumerable.WithCancellation(token))
            {
                if (token.IsCancellationRequested || await DeliverItem(item, emissionServices))
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (IsDisconnect(ex, token))
        {
            // The subscription ended while the stream or one of its callbacks was active.
        }
        catch (Exception ex) when (!IsFatal(ex))
        {
            logger.SubscriptionError(queryId, ex);
            await ReportErrorQuietly(subscription, ex, token);
        }
        finally
        {
            httpRequestContextAccessor.Current = previousContext;
        }

        // Returns true when the stream must stop.
        async Task<bool> DeliverItem(T item, IServiceProvider emissionServices)
        {
            var intercepted = await readModelInterceptors.InterceptEmission(typeof(T), item, emissionServices);
            token.ThrowIfCancellationRequested();
            var result = CreateDeliverableResult(correlationId, intercepted, paging);

            token.ThrowIfCancellationRequested();
            if (emissionGuards.HasGuards && guardServiceProvider is not null)
            {
                var request = new GuardRequest(queryId, identity, correlationId, guardServiceProvider, !hasDeliveredEmission);
                var (_, outcome) = await SendEmissionFrame(subscription, result, request, token);
                outcome.CheckError?.Throw();
                if (outcome.IsRefused)
                {
                    return await ApplyGuardVerdict(outcome.Refusal!.Value, queryId, onGuardTermination, token) == GuardOutcome.Stop;
                }
            }
            else
            {
                await onNext(result, token);
            }

            token.ThrowIfCancellationRequested();
            hasDeliveredEmission = true;
            return false;
        }
    }

    IDisposable BeginEnumerableEmissionIdentity(
        IHttpRequestContext context,
        ObservableQuerySubscriptionIdentity identity,
        IServiceProvider emissionServices) =>
        ObservableEmissionIdentity.Begin(
            context, emissionServices, identity.Principal ?? VerifiedCallerPrincipal.PrincipalFor(context), identity.AuthorizedTenant, accessor: httpRequestContextAccessor);

    void ReleaseWriteLock(SemaphoreSlim writeLock, CancellationToken token)
    {
        try
        {
            writeLock.Release();
        }
        catch (ObjectDisposedException) when (token.IsCancellationRequested)
        {
            // The write lock was disposed after connection cancellation.
        }
        catch (ObjectDisposedException ex)
        {
            logger.ErrorSendingMessage(ex);
        }
    }

    /// <summary>
    /// Runs the transport-agnostic keep-alive loop, guaranteeing that no more than the configured
    /// interval passes between messages sent to the client.
    /// </summary>
    /// <param name="keepAliveTracker">The <see cref="KeepAliveTracker"/> recording when messages were last sent.</param>
    /// <param name="sendKeepAlive">Sends a keep-alive message over the transport.</param>
    /// <param name="token">The <see cref="CancellationToken"/> that ends the loop.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The loop waits until a keep-alive is actually due relative to the last message sent, rather than
    /// waking on a fixed interval grid. A fixed grid defers the keep-alive to the next tick whenever a
    /// data message lands mid-interval, which lets the gap between messages grow to nearly twice the
    /// interval and causes clients watching for silence to drop an otherwise healthy connection.
    /// </remarks>
    async Task RunKeepAlive(KeepAliveTracker keepAliveTracker, Func<Task> sendKeepAlive, CancellationToken token)
    {
        var interval = arcOptions.Value.Query.KeepAliveInterval;

        if (interval <= TimeSpan.Zero)
        {
            return;
        }

        try
        {
            while (!token.IsCancellationRequested)
            {
                var remaining = keepAliveTracker.GetTimeUntilNextKeepAlive(interval);

                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, token);
                    continue;
                }

                await sendKeepAlive();

                // A successful send records activity, so the next iteration waits a full interval.
                // If the send failed without recording anything, wait one interval anyway so that a
                // persistently failing transport cannot spin this loop.
                if (keepAliveTracker.GetTimeUntilNextKeepAlive(interval) <= TimeSpan.Zero)
                {
                    await Task.Delay(interval, token);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown — nothing to report.
        }
    }
}
