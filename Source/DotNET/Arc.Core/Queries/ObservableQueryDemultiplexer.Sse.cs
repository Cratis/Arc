// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Arc.EndpointGroups;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries;

public partial class ObservableQueryDemultiplexer
{
    const int MaximumInitialSubscriptionBytes = 4 * 1024;

    /// <inheritdoc/>
    public async Task HandleSSEConnection(IHttpRequestContext context)
    {
        var connectionId = Guid.NewGuid().ToString();

        logger.SseClientConnected(connectionId);

        // A POST opens the stream with the subscription in its body. The subscription lives where the stream lives, so it never depends on
        // which replica a later request reaches. It is always on: a JSON POST is preflighted across origins, unlike the GET below.
        var opensWithBody = string.Equals(context.Method, "POST", StringComparison.OrdinalIgnoreCase);
        var singleRequestSubscribe = arcOptions.Value.Query.SingleRequestSubscribe;
        var hasInitialSubscription = context.Query.TryGetValue("subscribe", out var encoded);
        if (!opensWithBody && hasInitialSubscription && !AllowsInitialSubscription(context, singleRequestSubscribe))
        {
            return;
        }

        if (opensWithBody && !IsJsonRequest(context))
        {
            context.SetStatusCode(415);
            return;
        }

        using var request = HttpRequestContextAccessor.BeginRequest(httpRequestContextAccessor, context);
        if (!AdmitTenant(context))
        {
            return;
        }

        ObservableQuerySSESubscribeRequest? subscription = null;
        if (opensWithBody)
        {
            subscription = await ReadSseSubscriptionBody(context, connectionId);
            if (subscription is null)
            {
                return;
            }
        }
        else if (hasInitialSubscription)
        {
            subscription = ReadInitialSseSubscription(context, connectionId, encoded);
            if (subscription is null)
            {
                return;
            }
        }

        context.SetSseResponseHeaders();

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            context.RequestAborted,
            hostApplicationLifetime.ApplicationStopping);

        var state = new SSEConnectionState(context, linkedCts, ObservableQueryCaller.CapturedFrom(context), context.GetEndpointGroupScope())
        {
            SupportsUnavailable = SupportsUnavailable(context)
        };
        _sseConnections[connectionId] = state;

#pragma warning disable CA2025 // keepAliveTask is always awaited in the finally block before linkedCts is disposed
        var keepAliveTask = RunSseKeepAlive(state);
#pragma warning restore CA2025

        try
        {
            // Send the Connected message so the client knows its connection ID for POST requests, and the
            // keep-alive interval it should expect messages on.
            var connected = ObservableQueryHubMessage.CreateConnected(connectionId, arcOptions.Value.Query.KeepAliveInterval, state.SupportsUnavailable);
            connected.SupportsSingleRequestSubscribe = singleRequestSubscribe || opensWithBody;
            var sent = await SendSseMessage(state, connected, linkedCts.Token);

            if (sent && subscription is not null)
            {
                using var receipt = OperationContextScope.Begin(context.RequestServices);
                await SubscribeSse(context, state, subscription, closeOnRejectedCredential: true);
            }

            // Block until the client disconnects or the server shuts down.
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            linkedCts.Token.Register(() => tcs.TrySetResult());
            await tcs.Task;
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown — nothing to report.
        }
        finally
        {
            _sseConnections.TryRemove(connectionId, out _);

            // Signal cancellation and drain the keep-alive loop before disposing the per-subscription
            // resources, so an in-flight emission observes the cancellation and stops touching the write lock
            // and cancellation source before they are torn down, rather than racing against their disposal.
            await linkedCts.CancelAsync();
            await keepAliveTask;

            state.Subscriptions.Dispose();
        }

        logger.SseClientDisconnected(connectionId);
    }

    /// <inheritdoc/>
    public async Task HandleSSESubscribe(IHttpRequestContext context)
    {
        using var receipt = OperationContextScope.Begin(context.RequestServices);
        ObservableQuerySSESubscribeRequest? body;
        try
        {
            body = await context.ReadBodyAsJson(typeof(ObservableQuerySSESubscribeRequest), context.RequestAborted)
                as ObservableQuerySSESubscribeRequest;
        }
        catch (Exception ex) when (
            context.RequestAborted.IsCancellationRequested &&
            ex is OperationCanceledException or IOException)
        {
            return;
        }

        if (!IsValidSubscribeRequest(body))
        {
            context.SetStatusCode(400);
            return;
        }

        var state = ResolveOwnedConnection(context, body.ConnectionId);
        if (state is null)
        {
            context.SetStatusCode(await IsRejected(HasRejectedSseCredential(context, body.Request), context) ? 401 : 404);
            return;
        }

        var wasUnauthorized = await SubscribeSse(context, state, body);
        context.SetStatusCode(wasUnauthorized ? 401 : 200);
    }

    /// <inheritdoc/>
    public async Task HandleSSEUnsubscribe(IHttpRequestContext context)
    {
        var body = await context.ReadBodyAsJson(typeof(ObservableQuerySSEUnsubscribeRequest), context.RequestAborted)
            as ObservableQuerySSEUnsubscribeRequest;
        if (!IsValidUnsubscribeRequest(body))
        {
            context.SetStatusCode(400);
            return;
        }

        var state = ResolveOwnedConnection(context, body.ConnectionId);
        if (state is null)
        {
            context.SetStatusCode(404);
            return;
        }

        var accepted = state.Subscriptions.TryUnsubscribe(body.QueryId, body.Revision);
        if (accepted)
        {
            logger.ClientUnsubscribed(body.QueryId);
        }

        context.SetStatusCode(200);
    }

    static bool IsValidUnsubscribeRequest([NotNullWhen(true)] ObservableQuerySSEUnsubscribeRequest? body) =>
        body is not null
        && !string.IsNullOrEmpty(body.ConnectionId)
        && !string.IsNullOrEmpty(body.QueryId)
        && ObservableQuerySubscriptionRevision.IsValid(body.Revision);

    static bool IsValidSubscribeRequest([NotNullWhen(true)] ObservableQuerySSESubscribeRequest? body) =>
        body is not null
        && !string.IsNullOrEmpty(body.ConnectionId)
        && !string.IsNullOrEmpty(body.QueryId)
        && body.Request is not null
        && ObservableQuerySubscriptionRevision.IsValid(body.Revision);

    static bool IsJsonRequest(IHttpRequestContext context) =>
        context.Headers.TryGetValue("Content-Type", out var contentType) &&
        contentType.Split(';')[0].Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Cancels a <see cref="CancellationTokenSource"/> while tolerating it already having been disposed as the
    /// connection ended — cancelling a disposed source would otherwise throw <see cref="ObjectDisposedException"/>.
    /// </summary>
    /// <param name="cts">The <see cref="CancellationTokenSource"/> to cancel.</param>
    /// <returns>Awaitable task.</returns>
    static async Task CancelQuietly(CancellationTokenSource cts)
    {
        try
        {
            await cts.CancelAsync();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed as the connection ended — nothing to cancel.
        }
    }

    /// <summary>
    /// Reads the verdict of a credential check that ran before the subscription was reserved.
    /// </summary>
    /// <param name="credentialCheck">The credential check.</param>
    /// <param name="context">The request.</param>
    /// <returns>Whether the credential was rejected. False when the check failed.</returns>
    /// <remarks>
    /// A failed check is not a verdict. Preparing the subscription awaits the same check, so the failure is reported
    /// for the query and never admits it.
    /// </remarks>
    static async Task<bool> IsRejected(Task<bool> credentialCheck, IHttpRequestContext context)
    {
        try
        {
            return await credentialCheck;
        }
        catch (Exception exception) when (!IsFatal(exception) && !context.RequestAborted.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Admits a GET that runs a query. Browsers do not preflight it, so it is opt-in and limited to same-origin or listed origins.
    /// </summary>
    /// <param name="context">The <see cref="IHttpRequestContext"/> of the request.</param>
    /// <param name="enabled">Whether <see cref="QueryOptions.SingleRequestSubscribe"/> is on.</param>
    /// <returns>True when the request may run the subscription; false when it was refused and the status set.</returns>
    bool AllowsInitialSubscription(IHttpRequestContext context, bool enabled)
    {
        if (!enabled)
        {
            context.SetStatusCode(400);
            return false;
        }

        var origin = context.Headers.TryGetValue("Origin", out var originValue) ? originValue : null;
        var host = context.Headers.TryGetValue("Host", out var hostValue) ? hostValue : null;
        var crossSiteWithoutOrigin = origin is null
            && context.Headers.TryGetValue("Sec-Fetch-Site", out var site)
            && string.Equals(site, "cross-site", StringComparison.OrdinalIgnoreCase);
        var allowed = arcOptions.Value.Query.AllowedWebSocketOrigins ?? [];
        if (crossSiteWithoutOrigin || !WebSocketOrigins.IsTrusted(origin, host, context.IsHttps, allowed))
        {
            context.SetStatusCode(403);
            return false;
        }

        return true;
    }

    ObservableQuerySSESubscribeRequest? ReadInitialSseSubscription(IHttpRequestContext context, string connectionId, string encoded)
    {
        // Valid base64url cannot decode to more bytes than it occupies in the URL.
        if (encoded.Length > MaximumInitialSubscriptionBytes)
        {
            context.SetStatusCode(414);
            return null;
        }

        try
        {
            var decoded = Base64Url.DecodeFromChars(encoded);
            var typeInfo = arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<InitialSseSubscription>();
            var initial = JsonSerializer.Deserialize(decoded, typeInfo);
            if (initial is not null && !string.IsNullOrEmpty(initial.Request?.QueryName))
            {
                var body = new ObservableQuerySSESubscribeRequest(connectionId, initial.QueryId, initial.Request, initial.Revision);
                if (IsValidSubscribeRequest(body))
                {
                    return body;
                }
            }
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            // Invalid input is rejected without logging the payload or deserialization exception.
        }

        context.SetStatusCode(400);
        return null;
    }

    async Task<ObservableQuerySSESubscribeRequest?> ReadSseSubscriptionBody(IHttpRequestContext context, string connectionId)
    {
        try
        {
            var initial = await context.ReadBodyAsJson(typeof(InitialSseSubscription), context.RequestAborted) as InitialSseSubscription;
            if (initial is not null && !string.IsNullOrEmpty(initial.Request?.QueryName))
            {
                var body = new ObservableQuerySSESubscribeRequest(connectionId, initial.QueryId, initial.Request, initial.Revision);
                if (IsValidSubscribeRequest(body))
                {
                    return body;
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // Invalid input is rejected without logging the payload or deserialization exception.
        }
        catch (Exception exception) when (
            context.RequestAborted.IsCancellationRequested &&
            exception is OperationCanceledException or IOException)
        {
            return null;
        }

        context.SetStatusCode(400);
        return null;
    }

    async Task<bool> HasRejectedSseCredential(IHttpRequestContext context, ObservableQuerySubscriptionRequest request)
    {
        var queryName = new FullyQualifiedQueryName(request.QueryName);
        return IsServedOnRequestPort(queryName, context) &&
            await HasRejectedOperationCredential(queryName, context, context.RequestAborted);
    }

    async Task<bool> SubscribeSse(
        IHttpRequestContext context,
        SSEConnectionState state,
        ObservableQuerySSESubscribeRequest body,
        bool closeOnRejectedCredential = false)
    {
        var credentialCheck = HasRejectedSseCredential(context, body.Request);
        if (await IsRejected(credentialCheck, context))
        {
            // Do not advance the revision, cancel a live operation or send a terminal notice to it.
            await SendSseFrame(
                state,
                ObservableQueryHubMessage.CreateUnauthorized(body.QueryId, body.Revision),
                _ => Task.FromResult(state.Subscriptions.IsActive(body.QueryId)
                    ? ObservableQueryEmissionVerdict.Suppress
                    : ObservableQueryEmissionVerdict.Allow),
                context.RequestAborted);
            if (closeOnRejectedCredential)
            {
                await CancelQuietly(state.CancellationTokenSource);
            }

            return true;
        }

        // Reserve this query id before awaiting the query pipeline. Revision ordering makes duplicates idempotent,
        // ignores stale work, and lets an unsubscribe tombstone arrive before its delayed subscribe.
        var operation = ReserveSubscription(
            state.Subscriptions,
            body.QueryId,
            body.Revision,
            state.CancellationToken);
        if (operation is null)
        {
            return false;
        }

        logger.ClientSubscribed(body.Request.QueryName, body.QueryId);
        var scope = new ObservableQuerySubscriptionServiceScope(serviceProvider);
        try
        {
            var subscriptionContext = new ObservableQuerySubscriptionHttpRequestContext(
                context,
                state.Context,
                scope.ServiceProvider,
                operation.Token);

            var session = new SubscriptionSession
            {
                SubscriptionContext = subscriptionContext,
                Subscriptions = state.Subscriptions,
                ConnectionId = body.ConnectionId,
                ConnectionCancellation = state.CancellationTokenSource,
                QueryId = body.QueryId,
                Request = body.Request,
                Operation = operation,
                Protocol = "SSE",
                RejectedCredentialCheck = credentialCheck,
                SupportsUnavailable = state.SupportsUnavailable,
                Scope = scope,
                Send = (message, operationToken) => SendSseMessage(state, message, operationToken),
                SendChecked = (message, check, operationToken) => SendSseFrame(state, message, check, operationToken)
            };
            return await EstablishSubscription(session, context);
        }
        finally
        {
            // A live stream took ownership of the scope; for every other exit path this releases it.
            await DisposeSubscriptionScope(scope);
        }
    }

    async Task<bool> SendSseMessage(SSEConnectionState state, ObservableQueryHubMessage message, CancellationToken operationToken) =>
        (await SendSseFrame(state, message, null, operationToken)).Sent;

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> SendSseFrame(
        SSEConnectionState state,
        ObservableQueryHubMessage message,
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check,
        CancellationToken operationToken)
    {
        var writeLock = state.WriteLock;
        var cts = state.CancellationTokenSource;
        var writeLockHeld = false;

        try
        {
            await writeLock.WaitAsync(operationToken);
            writeLockHeld = true;

            return await WriteSseMessage(state, message, check, operationToken);
        }
        catch (HttpListenerException)
        {
            // Client disconnected — cancel the connection token source to trigger cleanup.
            await CancelQuietly(cts);
        }
        catch (IOException)
        {
            // On macOS and some .NET runtimes, HttpListener throws IOException for broken-pipe
            // instead of HttpListenerException — treat identically.
            await CancelQuietly(cts);
        }
        catch (ArgumentNullException ex) when (ex.ParamName == "array")
        {
            // StreamPipeWriter can throw this during response teardown when writes race with transport shutdown.
            await CancelQuietly(cts);
        }
        catch (Exception ex) when (
            operationToken.IsCancellationRequested &&
            ex is OperationCanceledException or ObjectDisposedException)
        {
            // Normal shutdown or subscription cancellation — nothing to report.
        }
        catch (Exception ex) when (!IsFatal(ex))
        {
            logger.ErrorSendingMessage(ex);
        }
        finally
        {
            if (writeLockHeld)
            {
                ReleaseWriteLock(writeLock, operationToken);
            }
        }

        return (false, ObservableQueryFrameOutcome.Passed);
    }

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> WriteSseMessage(
        SSEConnectionState state,
        ObservableQueryHubMessage message,
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check,
        CancellationToken operationToken)
    {
        if (check is not null)
        {
            var outcome = await CheckFrame(check, operationToken);
            if (!outcome.CanWrite)
            {
                return (false, outcome);
            }
        }

        var json = JsonSerializer.Serialize(message, arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<ObservableQueryHubMessage>());
        await state.Context.Write($"data: {json}\n\n", operationToken);
        operationToken.ThrowIfCancellationRequested();
        state.KeepAliveTracker.RecordMessageSent();
        return (true, ObservableQueryFrameOutcome.Passed);
    }

    Task RunSseKeepAlive(SSEConnectionState state) =>
        RunKeepAlive(
            state.KeepAliveTracker,
            () => SendSseMessage(state, ObservableQueryHubMessage.CreatePing(), state.CancellationTokenSource.Token),
            state.CancellationTokenSource.Token);

    /// <summary>
    /// Resolves the SSE connection <paramref name="connectionId"/> names, but only for the caller that opened it.
    /// </summary>
    /// <param name="context">The <see cref="IHttpRequestContext"/> of the control request.</param>
    /// <param name="connectionId">The connection identifier carried in the control request body.</param>
    /// <returns>The <see cref="SSEConnectionState"/>, or null when there is no such connection or it belongs to another caller.</returns>
    /// <remarks>
    /// Both outcomes are deliberately indistinguishable to the caller, so that probing connection identifiers
    /// reveals nothing about which ones exist.
    /// </remarks>
    SSEConnectionState? ResolveOwnedConnection(IHttpRequestContext context, string connectionId)
    {
        if (!_sseConnections.TryGetValue(connectionId, out var state))
        {
            logger.SseUnknownConnection(connectionId);
            return null;
        }

        if (!state.Caller.IsSameCallerAs(ObservableQueryCaller.CapturedFrom(context)))
        {
            logger.SseConnectionNotOwnedByCaller(connectionId);
            return null;
        }

        // A connection is bound to the endpoint groups of the port it was opened on. A control request from a
        // port serving other groups is rejected the same way as an unknown connection, with no fallback.
        if (!state.EndpointGroupScope.IsSameAs(context.GetEndpointGroupScope()))
        {
            logger.SseConnectionInOtherEndpointGroups(connectionId);
            return null;
        }

        return state;
    }

    /// <summary>
    /// The subscription payload carried by the GET; its connection identifier is assigned by the server.
    /// </summary>
    /// <param name="QueryId">The client-assigned query identifier.</param>
    /// <param name="Request">The query request.</param>
    /// <param name="Revision">The optional subscription revision.</param>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
    internal sealed record InitialSseSubscription(string QueryId, ObservableQuerySubscriptionRequest Request, long? Revision = null);

    sealed record SSEConnectionState(
        IHttpRequestContext Context,
        CancellationTokenSource CancellationTokenSource,
        ObservableQueryCaller Caller,
        EndpointGroupScope EndpointGroupScope)
    {
        public required bool SupportsUnavailable { get; init; }

        public ObservableQuerySubscriptionStates Subscriptions { get; } = new();
        public CancellationToken CancellationToken { get; } = CancellationTokenSource.Token;
        public KeepAliveTracker KeepAliveTracker { get; } = new();
        public SemaphoreSlim WriteLock { get; } = new(1, 1);
    }
}
