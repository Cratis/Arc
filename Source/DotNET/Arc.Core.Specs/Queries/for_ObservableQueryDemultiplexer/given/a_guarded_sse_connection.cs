// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

/// <summary>
/// Drives a full SSE connection: every query id in <see cref="a_guarded_connection._queryIds"/> is subscribed through
/// its own POST, the spec's script then runs against the live subscriptions, and the client disconnects.
/// </summary>
public class a_guarded_sse_connection : a_guarded_connection
{
    protected IHttpRequestContext _connectionContext;
    protected ConcurrentQueue<string> _messages;
    protected ConcurrentDictionary<string, int> _subscribeStatusCodes;

    protected CancellationTokenSource _connectionCancellation;

    /// <summary>
    /// The services of the request that opened the stream, when a spec needs them to differ from the admission services.
    /// </summary>
    protected IServiceProvider? _streamServices;
    protected string _connectionId;

    /// <summary>
    /// What the stream does once a message has been recorded; a spec returns an incomplete task to hold the writer.
    /// </summary>
    protected Func<string, Task> _beforeWriteCompletes = _ => Task.CompletedTask;

    void Establish()
    {
        _messages = [];
        _subscribeStatusCodes = new();
        _connectionId = string.Empty;
        _connectionCancellation = new CancellationTokenSource();

        _connectionContext = Substitute.For<IHttpRequestContext>();
        _connectionContext.RequestAborted.Returns(_connectionCancellation.Token);

        // A query subscribed with a control POST runs with the stream's services: the POST's are disposed when it is answered.
        _connectionContext.RequestServices.Returns(_ => _streamServices ?? _admissionServices);

        // The GET that opens the stream is authenticated exactly as the control POSTs that follow it are, and the
        // demultiplexer only accepts a control request from the caller that opened the connection.
        _connectionContext.User.Returns(_principal);
        _connectionContext.Write(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var message = callInfo.Arg<string>();
                _messages.Enqueue(message);
                _signals.Signal();
                return _beforeWriteCompletes(message);
            });
    }

    protected async Task RunConnection(Func<Task> script, long? revision = null)
    {
        var connectionTask = _hub.HandleSSEConnection(_connectionContext);
        await WaitFor(() => TryExtractConnectionId(out _connectionId));

        foreach (var queryId in _queryIds)
        {
            await _hub.HandleSSESubscribe(CreateSubscribeContext(queryId, revision));
        }

        await script();

        await _connectionCancellation.CancelAsync();
        await connectionTask;
    }

    protected async Task Unsubscribe(string queryId)
    {
        var unsubscribeContext = Substitute.For<IHttpRequestContext>();
        unsubscribeContext.RequestAborted.Returns(CancellationToken.None);
        unsubscribeContext.User.Returns(_principal);
        unsubscribeContext.ReadBodyAsJson(typeof(ObservableQuerySSEUnsubscribeRequest), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<object?>(new ObservableQuerySSEUnsubscribeRequest(_connectionId, queryId)));

        await _hub.HandleSSEUnsubscribe(unsubscribeContext);
    }

    protected int CountQueryResultsFor(string queryId) =>
        HubMessages.Count(_ => _.Type == ObservableQueryHubMessageType.QueryResult && _.QueryId == queryId);

    protected bool HasUnauthorizedFor(string queryId) =>
        HubMessages.Any(_ => _.Type == ObservableQueryHubMessageType.Unauthorized && _.QueryId == queryId);

    protected bool HasErrorFor(string queryId) =>
        HubMessages.Any(_ => _.Type == ObservableQueryHubMessageType.Error && _.QueryId == queryId);

    protected List<QueryResult> QueryResultsFor(string queryId) =>
        [.. HubMessages
            .Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult && _.QueryId == queryId && _.Payload is JsonElement)
            .Select(_ => JsonSerializer.Deserialize<QueryResult>(((JsonElement)_.Payload!).GetRawText(), _arcOptions.Value.JsonSerializerOptions))
            .Where(_ => _ is not null)
            .Select(_ => _!)];

    protected IEnumerable<ObservableQueryHubMessage> HubMessages =>
        _messages.Select(TryParseHubMessage).Where(_ => _ is not null).Select(_ => _!);

    protected IHttpRequestContext CreateSubscribeContext(string queryId, long? revision = null)
    {
        var subscribeContext = Substitute.For<IHttpRequestContext>();
        subscribeContext.RequestAborted.Returns(CancellationToken.None);
        subscribeContext.RequestServices.Returns(_admissionServices);

        // The subscribe POST carries the freshest identity; the demultiplexer transfers it onto the SSE connection.
        subscribeContext.User.Returns(_principal);
        subscribeContext.ReadBodyAsJson(typeof(ObservableQuerySSESubscribeRequest), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<object?>(CreateRequest()));
        subscribeContext.When(_ => _.SetStatusCode(Arg.Any<int>()))
            .Do(callInfo => _subscribeStatusCodes[queryId] = callInfo.Arg<int>());
        return subscribeContext;

        ObservableQuerySSESubscribeRequest CreateRequest()
        {
            var request = new ObservableQuerySSESubscribeRequest(
                _connectionId,
                queryId,
                new ObservableQuerySubscriptionRequest(QueryName, RawArguments, TransferMode: _transferMode));
            typeof(ObservableQuerySSESubscribeRequest).GetProperty("Revision")!.SetValue(request, revision);
            return request;
        }
    }

    protected IHttpRequestContext CreateUnsubscribeContext(string queryId, long? revision = null)
    {
        var unsubscribeContext = Substitute.For<IHttpRequestContext>();
        unsubscribeContext.RequestAborted.Returns(CancellationToken.None);
        unsubscribeContext.User.Returns(_principal);
        unsubscribeContext.ReadBodyAsJson(typeof(ObservableQuerySSEUnsubscribeRequest), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<object?>(CreateRequest()));
        unsubscribeContext.When(_ => _.SetStatusCode(Arg.Any<int>()))
            .Do(callInfo => _subscribeStatusCodes[queryId] = callInfo.Arg<int>());
        return unsubscribeContext;

        ObservableQuerySSEUnsubscribeRequest CreateRequest()
        {
            var request = new ObservableQuerySSEUnsubscribeRequest(_connectionId, queryId);
            typeof(ObservableQuerySSEUnsubscribeRequest).GetProperty("Revision")!.SetValue(request, revision);
            return request;
        }
    }

    protected bool TryExtractConnectionId(out string connectionId)
    {
        connectionId = string.Empty;

        foreach (var hubMessage in HubMessages)
        {
            if (hubMessage.Type != ObservableQueryHubMessageType.Connected || hubMessage.Payload is not JsonElement payload)
            {
                continue;
            }

            connectionId = payload.GetString() ?? string.Empty;
            return !string.IsNullOrEmpty(connectionId);
        }

        return false;
    }

    ObservableQueryHubMessage? TryParseHubMessage(string sseMessage)
    {
        if (!sseMessage.StartsWith("data: ", StringComparison.Ordinal))
        {
            return null;
        }

        var json = sseMessage["data: ".Length..].Trim();
        return JsonSerializer.Deserialize<ObservableQueryHubMessage>(json, _arcOptions.Value.JsonSerializerOptions);
    }
}
