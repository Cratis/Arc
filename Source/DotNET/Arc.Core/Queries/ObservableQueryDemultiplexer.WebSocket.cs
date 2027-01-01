// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries;

public partial class ObservableQueryDemultiplexer
{
    const int MaxWebSocketMessageSize = 64 * 1024;

    /// <inheritdoc/>
    public async Task HandleWebSocketConnection(IHttpRequestContext context)
    {
        logger.WebSocketClientConnected();

        using var request = HttpRequestContextAccessor.BeginRequest(httpRequestContextAccessor, context);
        if (!AdmitTenant(context))
        {
            return;
        }

        var connectionId = $"ws-{Interlocked.Increment(ref _nextConnectionId)}";
        using var webSocket = await context.WebSockets.AcceptWebSocket(context.RequestAborted);
        var subscriptions = new ObservableQuerySubscriptionStates();
        var writeLock = new SemaphoreSlim(1, 1);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            context.RequestAborted,
            hostApplicationLifetime.ApplicationStopping);

        var keepAliveTracker = new KeepAliveTracker();
        var connection = new WebSocketConnection(webSocket, subscriptions, context, connectionId, keepAliveTracker, writeLock, linkedCts)
        {
            SupportsUnavailable = SupportsUnavailable(context)
        };
        var keepAliveTask = Task.CompletedTask;

        try
        {
            // Advertise capabilities before reading the client's initial legacy subscriptions. A capable client can
            // then replace them with revision-aware subscriptions without losing compatibility with older servers.
            await SendWebSocketMessage(
                connection,
                ObservableQueryHubMessage.CreateConnected(connectionId, arcOptions.Value.Query.KeepAliveInterval, connection.SupportsUnavailable),
                linkedCts.Token);

#pragma warning disable CA2025 // keepAliveTask is always awaited in the finally block before linkedCts is disposed
            keepAliveTask = RunWebSocketKeepAlive(connection, linkedCts.Token);
#pragma warning restore CA2025
            await ReadWebSocketMessages(connection, linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown — nothing to report.
        }
        catch (WebSocketException ex)
        {
            logger.ErrorProcessingMessage(ex);
        }
        finally
        {
            await linkedCts.CancelAsync();
            await keepAliveTask;
            await connection.WhenIdle();
            subscriptions.Dispose();

            healthTracker.RemoveConnection(connectionId);
            writeLock.Dispose();
            connection.Concurrency.Dispose();

            logger.WebSocketClientDisconnected();
        }
    }

    static bool SupportsUnavailable(IHttpRequestContext context) =>
        context.Query.TryGetValue("supportsUnavailable", out var value) && bool.TryParse(value, out var supported) && supported;

    static bool AdmitTenant(IHttpRequestContext context)
    {
        try
        {
            if (context.RequestServices.GetService<TenantMembershipVerification>()?.HasMembership == true)
            {
                _ = context.RequestServices.GetRequiredService<TenantIdAccessor>().ResolveVerified(context.RequestServices.GetRequiredService<ITenantIdResolver>());
            }

            return true;
        }
        catch
        {
            context.SetStatusCode(403);
            return false;
        }
    }

    static async Task<WebSocketReceiveResult?> TryReceiveWebSocketMessage(IWebSocket webSocket, byte[] buffer, CancellationToken token)
    {
        if (token.IsCancellationRequested || webSocket.State != WebSocketState.Open)
        {
            return null;
        }

        try
        {
            return await webSocket.Receive(new ArraySegment<byte>(buffer), token);
        }
        catch (WebSocketException)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    static async Task CloseOversizedWebSocketMessage(WebSocketConnection connection, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        await connection.WriteLock.WaitAsync(deadline.Token);
        try
        {
            await connection.WebSocket.Close(WebSocketCloseStatus.MessageTooBig, "Message exceeds 64 KiB", deadline.Token);
        }
        finally
        {
            connection.WriteLock.Release();
        }
    }

    static async Task CloseRejectedWebSocket(WebSocketConnection connection)
    {
        if (connection.WebSocket is not ICanCloseWebSocketOutput output)
        {
            await CancelQuietly(connection.Cancellation);
            return;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(connection.Cancellation.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await connection.WriteLock.WaitAsync(deadline.Token);
            try
            {
                if (connection.WebSocket.State == WebSocketState.Open)
                {
                    // Close the sending side without racing the connection's outstanding receive.
                    await output.CloseOutput(WebSocketCloseStatus.PolicyViolation, deadline.Token);
                }
            }
            finally
            {
                connection.WriteLock.Release();
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            await CancelQuietly(connection.Cancellation);
        }
    }

    async Task ReadWebSocketMessages(WebSocketConnection connection, CancellationToken token)
    {
        var webSocket = connection.WebSocket;
        var buffer = new byte[WebSocketBufferSize];
        await using var message = new MemoryStream();

        while (await TryReceiveWebSocketMessage(webSocket, buffer, token) is { } received)
        {
            if (received.CloseStatus.HasValue)
            {
                await webSocket.Close(received.CloseStatus.Value, received.CloseStatusDescription, token);
                break;
            }

            if (received.MessageType != System.Net.WebSockets.WebSocketMessageType.Text)
            {
                continue;
            }

            if (message.Length + received.Count > MaxWebSocketMessageSize)
            {
                await CloseOversizedWebSocketMessage(connection, token);
                break;
            }

            await message.WriteAsync(buffer.AsMemory(0, received.Count), token);
            if (received.EndOfMessage)
            {
                await TryProcessWebSocketText(connection, message, token);
                message.SetLength(0);
            }
        }
    }

    async Task TryProcessWebSocketText(WebSocketConnection connection, MemoryStream buffer, CancellationToken token)
    {
        try
        {
            var message = JsonSerializer.Deserialize(
                buffer.GetBuffer().AsSpan(0, (int)buffer.Length),
                arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<ObservableQueryHubMessage>());

            if (message is not null)
            {
                await ProcessWebSocketMessage(message, connection, token);
            }
        }
        catch (Exception ex) when (!IsFatal(ex))
        {
            logger.ErrorProcessingMessage(ex);
        }
    }

    async Task ProcessWebSocketMessage(ObservableQueryHubMessage message, WebSocketConnection connection, CancellationToken token)
    {
        // Any inbound message from the client counts as activity — no keep-alive needed.
        connection.KeepAliveTracker.RecordActivity();

        switch (message.Type)
        {
            case ObservableQueryHubMessageType.Subscribe:
                HandleWebSocketSubscribe(message, connection, token);
                break;

            case ObservableQueryHubMessageType.Unsubscribe:
                HandleWebSocketUnsubscribe(message, connection.Subscriptions);
                break;

            case ObservableQueryHubMessageType.Ping:
                await SendWebSocketMessage(connection, ObservableQueryHubMessage.CreatePong(message.Timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), token);
                break;
        }
    }

    void HandleWebSocketSubscribe(ObservableQueryHubMessage message, WebSocketConnection connection, CancellationToken token)
    {
        var context = connection.Context;
        using var receipt = OperationContextScope.Begin(context.RequestServices);
        var request = DeserializeSubscriptionRequest(message.Payload);
        if (request is null || string.IsNullOrEmpty(request.QueryName))
        {
            logger.MissingQueryName(message.QueryId);
            return;
        }

        if (!ObservableQuerySubscriptionRevision.IsValid(message.Revision))
        {
            return;
        }

        var queryId = message.QueryId ?? Guid.NewGuid().ToString();
        var operation = ReserveSubscription(connection.Subscriptions, queryId, message.Revision, token);
        if (operation is null)
        {
            return;
        }

        logger.ClientSubscribed(request.QueryName, queryId);
#pragma warning disable CA2000 // Ownership transfers to the session, or asynchronous cleanup is tracked by the connection in the catch.
        var scope = new ObservableQuerySubscriptionServiceScope(serviceProvider);
#pragma warning restore CA2000
        SubscriptionSession session;
        try
        {
            var subscriptionContext = new ObservableQuerySubscriptionHttpRequestContext(context, context, scope.ServiceProvider, operation.Token);

            session = new SubscriptionSession
            {
                SubscriptionContext = subscriptionContext,
                Subscriptions = connection.Subscriptions,
                ConnectionId = connection.ConnectionId,
                ConnectionCancellation = connection.Cancellation,
                QueryId = queryId,
                Request = request,
                Operation = operation,
                Protocol = "WebSocket",
                CloseOnRejectedCredential = () => CloseRejectedWebSocket(connection),
                SupportsUnavailable = connection.SupportsUnavailable,
                Scope = scope,
                Send = (outgoing, operationToken) => SendWebSocketMessage(connection, outgoing, operationToken),
                SendChecked = (outgoing, check, operationToken) => SendWebSocketFrame(connection, outgoing, check, operationToken)
            };
        }
        catch
        {
            connection.Track(DisposeSubscriptionScope(scope));
            throw;
        }

        // Establishing a subscription runs the whole query pipeline. Doing that inline would stop this connection from
        // reading anything else until it finished: every other subscribe, an unsubscribe, even a ping. A page opens
        // dozens of queries at once on its one connection, so they would run strictly one after the other and the
        // slowest query would hold up everything queued behind it. The revision was reserved above, in arrival order,
        // so running them side by side cannot reorder a replacement.
        connection.Track(EstablishWithinLimit(connection, session, context));
    }

    async Task EstablishWithinLimit(WebSocketConnection connection, SubscriptionSession session, IHttpRequestContext context)
    {
        // The subscription scope is released here unless a live stream took ownership of it.
        try
        {
            var operation = session.Operation;
            try
            {
                await connection.Concurrency.WaitAsync(operation.Token);
            }
            catch (OperationCanceledException)
            {
                // Replaced or disconnected while waiting for a turn; EstablishSubscription never ran to release it.
                TerminateSubscription(session.Subscriptions, session.QueryId, operation);
                operation.CompleteCreation();
                return;
            }

            try
            {
                await EstablishSubscription(session, context);
            }
            catch (Exception ex) when (!IsFatal(ex))
            {
                logger.ErrorProcessingMessage(ex);
            }
            finally
            {
                connection.Concurrency.Release();
            }
        }
        finally
        {
            await DisposeSubscriptionScope(session.Scope);
        }
    }

    void HandleWebSocketUnsubscribe(
        ObservableQueryHubMessage message,
        ObservableQuerySubscriptionStates subscriptions)
    {
        var queryId = message.QueryId;
        if (queryId is null)
        {
            return;
        }

        if (!ObservableQuerySubscriptionRevision.IsValid(message.Revision))
        {
            return;
        }

        var accepted = subscriptions.TryUnsubscribe(queryId, message.Revision);
        if (accepted)
        {
            logger.ClientUnsubscribed(queryId);
        }
    }

    async Task<bool> SendWebSocketMessage(WebSocketConnection connection, ObservableQueryHubMessage message, CancellationToken token) =>
        (await SendWebSocketFrame(connection, message, null, token)).Sent;

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> SendWebSocketFrame(
        WebSocketConnection connection,
        ObservableQueryHubMessage message,
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check,
        CancellationToken operationToken)
    {
        var webSocket = connection.WebSocket;
        var writeLock = connection.WriteLock;
        var lockHeld = false;

        try
        {
            if (webSocket.State != WebSocketState.Open)
            {
                return (false, ObservableQueryFrameOutcome.Passed);
            }

            await writeLock.WaitAsync(operationToken);
            lockHeld = true;

            return await WriteWebSocketMessage(connection, message, check, operationToken);
        }
        catch (Exception ex) when (
            (operationToken.IsCancellationRequested || connection.CancellationToken.IsCancellationRequested) &&
            ex is OperationCanceledException or ObjectDisposedException)
        {
            // Normal shutdown or subscription cancellation.
        }
        catch (Exception ex) when (!IsFatal(ex))
        {
            logger.ErrorSendingMessage(ex);
        }
        finally
        {
            if (lockHeld)
            {
                ReleaseWriteLock(writeLock, connection.CancellationToken);
            }
        }

        return (false, ObservableQueryFrameOutcome.Passed);
    }

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> WriteWebSocketMessage(
        WebSocketConnection connection,
        ObservableQueryHubMessage message,
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check,
        CancellationToken operationToken)
    {
        var webSocket = connection.WebSocket;
        if (webSocket.State != WebSocketState.Open)
        {
            return (false, ObservableQueryFrameOutcome.Passed);
        }

        if (check is not null)
        {
            var outcome = await CheckFrame(check, operationToken);
            if (!outcome.CanWrite)
            {
                return (false, outcome);
            }
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(message, arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<ObservableQueryHubMessage>());

        // Cancelling an in-flight send aborts the socket, not just this subscription.
        operationToken.ThrowIfCancellationRequested();
        await webSocket.Send(new ArraySegment<byte>(json), System.Net.WebSockets.WebSocketMessageType.Text, true, connection.CancellationToken);
        connection.KeepAliveTracker.RecordMessageSent();
        return (true, ObservableQueryFrameOutcome.Passed);
    }

    Task RunWebSocketKeepAlive(WebSocketConnection connection, CancellationToken token) =>
        RunKeepAlive(
            connection.KeepAliveTracker,
            () => SendWebSocketMessage(connection, ObservableQueryHubMessage.CreatePing(), token),
            token);

    sealed record WebSocketConnection(
        IWebSocket WebSocket,
        ObservableQuerySubscriptionStates Subscriptions,
        IHttpRequestContext Context,
        string ConnectionId,
        KeepAliveTracker KeepAliveTracker,
        SemaphoreSlim WriteLock,
        CancellationTokenSource Cancellation)
    {
        readonly System.Collections.Concurrent.ConcurrentDictionary<Task, byte> _inFlight = new();

        /// <summary>Gets the token cancelled when this connection ends.</summary>
        public CancellationToken CancellationToken { get; } = Cancellation.Token;

        /// <summary>Gets whether the opening request opted in to unavailable notifications.</summary>
        public required bool SupportsUnavailable { get; init; }

        /// <summary>Gets the limit on subscriptions being established at the same time on this connection.</summary>
        public SemaphoreSlim Concurrency { get; } = new(MaxConcurrentSubscriptionsPerConnection, MaxConcurrentSubscriptionsPerConnection);

        /// <summary>Remembers a subscription being established so the connection can wait for it before it is torn down.</summary>
        /// <param name="work">The work to track.</param>
        public void Track(Task work)
        {
            _inFlight[work] = 0;
            _ = work.ContinueWith(finished => _inFlight.TryRemove(finished, out _), TaskScheduler.Default);
        }

        /// <summary>Waits for every subscription still being established.</summary>
        /// <returns>A task that completes when none is left.</returns>
        public Task WhenIdle() => Task.WhenAll(_inFlight.Keys);
    }
}
