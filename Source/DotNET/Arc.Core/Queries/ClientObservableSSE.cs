// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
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
/// Represents an implementation of <see cref="IClientObservable"/> that uses Server-Sent Events (SSE) for streaming.
/// </summary>
/// <typeparam name="T">Type of data being observed.</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="ClientObservableSSE{T}"/> class.
/// </remarks>
/// <param name="queryContext">The <see cref="QueryContext"/> the observable is for.</param>
/// <param name="subject">The <see cref="ISubject{T}"/> the observable wraps.</param>
/// <param name="readModelInterceptors">The <see cref="IReadModelInterceptors"/> for intercepting read models.</param>
/// <param name="httpRequestContextAccessor">The <see cref="IHttpRequestContextAccessor"/> restored around each emission so tenant resolution sees the subscribing connection, not whatever ambient context the emitting thread happens to carry.</param>
/// <param name="arcOptions">The <see cref="ArcOptions"/>.</param>
/// <param name="hostApplicationLifetime">The <see cref="IHostApplicationLifetime"/>.</param>
/// <param name="emissionGuards">The <see cref="IObservableQueryEmissionGuards"/> consulted per emission when an application opts in with an <see cref="IGuardObservableQueryEmission"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
public class ClientObservableSSE<T>(
    QueryContext queryContext,
    ISubject<T> subject,
    IReadModelInterceptors readModelInterceptors,
    IHttpRequestContextAccessor httpRequestContextAccessor,
    IOptions<ArcOptions> arcOptions,
    IHostApplicationLifetime hostApplicationLifetime,
    IObservableQueryEmissionGuards emissionGuards,
    ILogger<ClientObservableSSE<T>> logger) : ClientObservableBase<T>(subject)
{
    /// <inheritdoc/>
    protected override async Task HandleConnectionCore(IHttpRequestContext context)
    {
        context.SetSseResponseHeaders();

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queryResult = new QueryResult();
        var hasDeliveredEmission = false;
        var isTerminated = false;
        using var cts = new CancellationTokenSource();
        using var linkedTokenSource = CancellationTokenSource.CreateLinkedTokenSource(hostApplicationLifetime.ApplicationStopping, context.RequestAborted, cts.Token);
        var drain = new DirectObservableEmissionDrain(cts);
        var backlog = new EmissionBacklog(arcOptions.Value.Query.MaxQueuedEmissionsPerSubscription);
        var emissionPrincipal = ObservableQuerySubscriptionHttpRequestContext.CaptureEmissionPrincipal(context, queryContext.AuthorizedPrincipal);
        var emissionTenant = queryContext.EmissionTenant ?? context.RequestServices.GetService<TenantIdAccessor>()?.Current;
        var nativeRequest = (context.RequestServices.GetService<IAuthorizationPolicyRuntime>() as IAuthorizationEmissionRuntime)?
            .CaptureLiveRequest(context.RequestServices);
        using var emissionGate = new SemaphoreSlim(1, 1);
        using var telemetry = new ObservableQueryTelemetry(context.RequestServices, queryContext.Name.Value, WellKnownTelemetryNames.ServerSentEventsTransport);

        IDisposable? subscription = null;
        Exception? failure = null;
        try
        {
            telemetry.Start();

            // Rx observers are Action<T> delegates, so async void is the only way to await inside them; exceptions are handled in the callbacks.
#pragma warning disable MA0147
            subscription = Subject.Subscribe(Next, Error, Complete);
#pragma warning restore MA0147
            await using var disconnectRegistration = linkedTokenSource.Token.Register(() =>
            {
                _ = drain.Cancel();
                tcs.TrySetResult();
            });

            await tcs.Task;
        }
        catch (Exception error)
        {
            failure = error;
        }
        finally
        {
            await drain.TerminateAsync(subscription, failure);
        }

        return;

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
                if (cts.IsCancellationRequested || isTerminated)
                {
                    return;
                }

                await WriteEmission(data, paging);
            }
            catch (Exception ex)
            {
                // A failure belongs to this connection alone: end it here rather than erroring the shared subject,
                // which would tear down every other subscriber of the same query.
                if (!cts.IsCancellationRequested)
                {
                    logger.ObservableAnErrorOccurred(ex);
                    isTerminated = true;
                    StopConnection();
                }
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

        async Task WriteEmission(T data, PagingInfo paging)
        {
            using var emissionIdentity = context is ObservableQuerySubscriptionHttpRequestContext selectedSubscription
                ? selectedSubscription.BeginEmission()
                : ObservableEmissionIdentity.Begin(context, context.RequestServices, emissionPrincipal, emissionTenant, queryContext.NativeEmissionRequest ?? nativeRequest, httpRequestContextAccessor);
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

            if (emissionGuards.HasGuards && !await IsEmissionAllowed())
            {
                return;
            }

            // A guard evaluating a concurrent emission may have terminated the stream while this one was being
            // intercepted and evaluated. The terminal unauthorized frame has already gone out, so nothing may be
            // written behind it.
            if (isTerminated)
            {
                return;
            }

            var json = JsonSerializer.Serialize(queryResult, arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<QueryResult>());
            var sseMessage = $"data: {json}\n\n";

            using var push = telemetry.BeginPush();
            await context.Write(sseMessage, cts.Token);
            push.Delivered();
            hasDeliveredEmission = true;
        }

        // The consumer cannot keep up: stop queueing for it. Cancelling ends the stream, which unsubscribes
        // from the producer; the client reconnects and receives a fresh result.
        void CloseOnBacklogOverflow()
        {
            logger.ObservableEmissionBacklogExceeded(queryContext.Name.Value, arcOptions.Value.Query.MaxQueuedEmissionsPerSubscription);
            StopConnection();
        }

        void StopConnection()
        {
            _ = drain.Cancel();
            tcs.TrySetResult();
        }

        // Returns true when the emission may be written. A denial also tells the client it is no longer authorized
        // and ends the stream; a suppression only withholds this one emission and leaves the stream running.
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
                // stream end reads it as a transport hiccup and reconnects straight into the same denial.
                var unauthorizedJson = JsonSerializer.Serialize(QueryResult.Unauthorized(queryContext.CorrelationId), arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<QueryResult>());
                await context.Write($"data: {unauthorizedJson}\n\n", cts.Token);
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
                var json = JsonSerializer.Serialize(ExceptionResponseMapping.StreamError(queryContext.CorrelationId, error, context.RequestServices, logger, arcOptions.Value.ExposeExceptionDetails), arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<QueryResult>());
                await context.Write($"data: {json}\n\n", cts.Token);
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

                StopConnection();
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
}
