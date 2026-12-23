// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Runtime.ExceptionServices;
using Cratis.Arc.Authorization;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Http;
using Cratis.Arc.Observability;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries;

/// <summary>
/// Represents an implementation of <see cref="IClientObservable"/>.
/// </summary>
/// <typeparam name="T">Type of data being observed.</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="ClientObservable{T}"/> class.
/// </remarks>
/// <param name="queryContext">The <see cref="QueryContext"/> the observable is for.</param>
/// <param name="subject">The <see cref="ISubject{T}"/> the observable wraps.</param>
/// <param name="readModelInterceptors">The <see cref="IReadModelInterceptors"/> for intercepting read models.</param>
/// <param name="httpRequestContextAccessor">The <see cref="IHttpRequestContextAccessor"/> restored around each emission so tenant resolution sees the subscribing connection, not whatever ambient context the emitting thread happens to carry.</param>
/// <param name="webSocketConnectionHandler">The <see cref="IWebSocketConnectionHandler"/>.</param>
/// <param name="hostApplicationLifetime">The <see cref="IHostApplicationLifetime"/>.</param>
/// <param name="emissionGuards">The <see cref="IObservableQueryEmissionGuards"/> consulted per emission when an application opts in with an <see cref="IGuardObservableQueryEmission"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
public class ClientObservable<T>(
    QueryContext queryContext,
    ISubject<T> subject,
    IReadModelInterceptors readModelInterceptors,
    IHttpRequestContextAccessor httpRequestContextAccessor,
    IWebSocketConnectionHandler webSocketConnectionHandler,
    IHostApplicationLifetime hostApplicationLifetime,
    IObservableQueryEmissionGuards emissionGuards,
    ILogger<ClientObservable<T>> logger) : ClientObservableBase<T>(subject)
{
    /// <summary>
    /// Notifies all subscribed and future observers about the arrival of the specified element in the sequence.
    /// </summary>
    /// <param name="next">The value to send to all observers.</param>
    public void OnNext(T next) => Subject.OnNext(next);

    /// <inheritdoc/>
    protected override async Task HandleConnectionCore(IHttpRequestContext context)
    {
        var webSocket = await context.WebSockets.AcceptWebSocket();
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queryResult = new QueryResult();
        var hasDeliveredEmission = false;
        var isTerminated = false;
        using var cts = new CancellationTokenSource();
        var drain = new DirectObservableEmissionDrain(cts);
        var backlogCapacity = BacklogCapacityFor(context);
        var backlog = new EmissionBacklog(backlogCapacity);
        var emissionPrincipal = ObservableQuerySubscriptionHttpRequestContext.CaptureEmissionPrincipal(context, queryContext.AuthorizedPrincipal);
        var emissionTenant = queryContext.EmissionTenant ?? context.RequestServices.GetService<TenantIdAccessor>()?.Current;
        var nativeRequest = (context.RequestServices.GetService<IAuthorizationPolicyRuntime>() as IAuthorizationEmissionRuntime)?
            .CaptureLiveRequest(context.RequestServices);
        using var receiveCts = new CancellationTokenSource();
        using var writeLock = new SemaphoreSlim(1, 1);
        using var emissionGate = new SemaphoreSlim(1, 1);
        using var telemetry = new ObservableQueryTelemetry(context.RequestServices, queryContext.Name.Value, WellKnownTelemetryNames.WebSocketTransport);

        IDisposable? subscription = null;
        var receiveTask = Task.CompletedTask;
        var receiverWatch = Task.CompletedTask;
        Exception? failure = null;
        Exception? terminationFailure = null;
        Exception? receiverFailure = null;
        using var linkedTokenSource = CancellationTokenSource.CreateLinkedTokenSource(hostApplicationLifetime.ApplicationStopping, context.RequestAborted, cts.Token);
        await using var disconnectRegistration = linkedTokenSource.Token.Register(() =>
        {
            _ = drain.Cancel();
            tcs.TrySetResult();
        });
        try
        {
            telemetry.Start();

            // Rx observers are Action<T> delegates, so async void is the only way to await inside them; exceptions are handled in the callbacks.
#pragma warning disable MA0147
            subscription = Subject.Subscribe(Next, Error, Complete);
#pragma warning restore MA0147
            receiveTask = Receive();
            receiverWatch = receiveTask.ContinueWith(
                completed =>
                {
                    _ = drain.Cancel();
                    tcs.TrySetResult();
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            await tcs.Task;
        }
        catch (Exception error)
        {
            failure = error;
        }
        finally
        {
            // Completion does not cancel writes: accepted callbacks finish before the socket and request scope
            // are released. On any failure, cancellation and unsubscription may fail too, but cannot skip the drain.
            try
            {
                await drain.TerminateAsync(subscription, failure, receiveCts.CancelAsync);
            }
            catch (Exception error)
            {
                terminationFailure = error;
            }

            try
            {
                await receiveTask;
            }
            catch (Exception error)
            {
                receiverFailure = error;
            }

            await receiverWatch;
        }

        ThrowTeardownFailures(terminationFailure, receiverFailure);

        return;

        async Task Receive() => await webSocketConnectionHandler.HandleIncomingMessages(webSocket, writeLock, receiveCts.Token);

        async void Next(T data)
        {
            if (!backlog.TryEnter(drain, CloseOnBacklogOverflow))
            {
                return;
            }

            var gateHeld = false;
            try
            {
                var paging = ObservableQueryPaging.PagingFor(data, queryContext);
                await emissionGate.WaitAsync(cts.Token);
                gateHeld = true;
                await EmitWithinGate(data, paging);
            }
            catch (Exception ex)
            {
                ReportFailure(ex);
            }
            finally
            {
                if (gateHeld)
                {
                    emissionGate.Release();
                }

                backlog.Leave(drain);
            }
        }

        // The consumer cannot keep up: stop queueing for it. Cancelling ends the connection, which unsubscribes
        // from the producer; the client reconnects and receives a fresh result.
        void CloseOnBacklogOverflow()
        {
            logger.ObservableEmissionBacklogExceeded(queryContext.Name.Value, backlogCapacity);
            _ = drain.Cancel();
            tcs.TrySetResult();
        }

        async Task EmitWithinGate(T data, PagingInfo paging)
        {
            if (cts.IsCancellationRequested || isTerminated)
            {
                return;
            }

            using var emissionIdentity = BeginEmissionIdentity();
            if (data is null)
            {
                // A single-document observable emits default/null to report "no such document" (removed,
                // updated out of the filter, or never found) rather than completing the observable — the
                // emission is forwarded below like any other, not dropped.
                logger.ObservableForwardingNullItem();
            }

            queryResult.Paging = paging;

            // Next() is invoked by the subject's producer on its own thread, where the AsyncLocal tenant
            // context set up for this connection does not flow. Restoring it here — and resolving through
            // the connection's own request-scoped provider rather than the root — ensures the interceptor
            // releases compliance/PII data under this subscription's tenant, not whichever tenant happened
            // to resolve first.
            queryResult.Data = await readModelInterceptors.InterceptEmission(typeof(T), data, context.RequestServices);

            if (await IsBlockedBeforePush())
            {
                return;
            }

            await PushEmission();
        }

        // A guard evaluating a concurrent emission may have terminated the connection while this one was
        // being intercepted and evaluated. The terminal unauthorized frame has already gone out, so nothing
        // may be written behind it.
        async Task<bool> IsBlockedBeforePush() =>
            (emissionGuards.HasGuards && !await IsEmissionAllowed()) || isTerminated;

        IDisposable BeginEmissionIdentity() => context is ObservableQuerySubscriptionHttpRequestContext selectedSubscription
            ? selectedSubscription.BeginEmission()
            : ObservableEmissionIdentity.Begin(context, context.RequestServices, emissionPrincipal, emissionTenant, queryContext.NativeEmissionRequest ?? nativeRequest, httpRequestContextAccessor);

        void ReportFailure(Exception emissionError)
        {
            if (!cts.IsCancellationRequested)
            {
                Subject.OnError(emissionError);
            }
        }

        async Task PushEmission()
        {
            using var push = telemetry.BeginPush();
            var result = await WebSocketSends.Send(webSocketConnectionHandler, webSocket, queryResult, writeLock, cts.Token);
            if (result.Error is not null)
            {
                ReportFailure(result.Error);
                return;
            }

            if (result.Status == WebSocketSendStatus.Sent)
            {
                push.Delivered();

                // A completed transport write is not an acknowledgment from the client.
                hasDeliveredEmission = true;
            }
        }

        // Returns true when the emission may be written. A denial also tells the client it is no longer authorized
        // and ends the connection; a suppression only withholds this one emission and leaves the stream running.
        async Task<bool> IsEmissionAllowed()
        {
            var verdict = await emissionGuards.Guard(new ObservableQueryEmissionContext(
                queryContext.Name,
                queryContext.Arguments ?? QueryArguments.Empty,
                emissionPrincipal,
                queryContext.CorrelationId,
                context.RequestServices,
                !hasDeliveredEmission,
                cts.Token)
            {
                SubscriptionScopeSnapshot = queryContext.SubscriptionScopeSnapshot
            });

            if (verdict == ObservableQueryEmissionVerdict.Allow)
            {
                return true;
            }

            if (verdict is ObservableQueryEmissionVerdict.DenyAndTerminate or ObservableQueryEmissionVerdict.Unavailable)
            {
                logger.ObservableEmissionDenied();
                isTerminated = true;

                // Send the terminal unauthorized result before the stream goes away — a client that only sees the
                // socket close reads it as a transport hiccup and reconnects straight into the same denial.
                await webSocketConnectionHandler.SendMessage(webSocket, QueryResult.Unauthorized(queryContext.CorrelationId), writeLock, cts.Token);
                Complete();
            }
            else
            {
                logger.ObservableEmissionSuppressed();
            }

            return false;
        }
        async void Error(Exception error)
        {
            if (!drain.TryEnter())
            {
                return;
            }

            logger.ObservableAnErrorOccurred(error);
            var gateHeld = false;
            try
            {
                await emissionGate.WaitAsync(cts.Token);
                gateHeld = true;
                if (linkedTokenSource.IsCancellationRequested || isTerminated)
                {
                    return;
                }

                isTerminated = true;
                var sendError = await webSocketConnectionHandler.SendMessage(webSocket, ExceptionResponseMapping.StreamError(queryContext.CorrelationId, error, context.RequestServices, logger, ExceptionDetailRedactor.ExposeFor(context.RequestServices)), writeLock, cts.Token);
                if (sendError is not null)
                {
                    logger.ObservableAnErrorOccurred(sendError);
                }
            }
            catch (Exception sendError)
            {
                logger.ObservableAnErrorOccurred(sendError);
            }
            finally
            {
                if (gateHeld)
                {
                    emissionGate.Release();
                }

                _ = drain.Cancel();
                tcs.TrySetResult();
                drain.Exit();
            }
        }
        void Complete()
        {
            if (!cts.IsCancellationRequested)
            {
                logger.ObservableCompleted();
            }
            tcs.TrySetResult();
        }
    }

    /// <summary>
    /// Reads the emission backlog capacity from the connection's services, as this observable has no options constructor parameter
    /// (it is activated by reflection and built by hand in specs).
    /// </summary>
    /// <param name="context">The <see cref="IHttpRequestContext"/> of the connection.</param>
    /// <returns>The configured capacity, or the default when none is configured.</returns>
    static int BacklogCapacityFor(IHttpRequestContext context) =>
        context.RequestServices.GetService<IOptions<ArcOptions>>()?.Value.Query.MaxQueuedEmissionsPerSubscription
            ?? new QueryOptions().MaxQueuedEmissionsPerSubscription;

    static void ThrowTeardownFailures(Exception? terminationFailure, Exception? receiverFailure)
    {
        if (terminationFailure is not null && receiverFailure is not null)
        {
            throw new ObservableQueryTeardownFailed([terminationFailure, receiverFailure]);
        }

        if (terminationFailure is not null || receiverFailure is not null)
        {
            ExceptionDispatchInfo.Capture(terminationFailure ?? receiverFailure!).Throw();
        }
    }
}
