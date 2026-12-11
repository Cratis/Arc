// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Cratis.Arc.Http;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_the_query_is_denied_in_both_subscription_flows : given.an_observable_query_demultiplexer
{
    readonly ConcurrentQueue<ObservableQueryHubMessage> _initialFrames = new();
    readonly ConcurrentQueue<ObservableQueryHubMessage> _legacyFrames = new();
    IHttpRequestContext _post;
    IHttpRequestContext _initialGet;

    void Establish() =>
        _fallbackAuthorization.IsAuthorized(Arg.Any<IHttpRequestContext>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(false);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        _initialGet = CreateStream(_initialFrames, cancellation.Token);
        const string body = """{"queryId":"denied","revision":4,"request":{"queryName":"Example.Protected"}}""";
        _initialGet.Query.Returns(new Dictionary<string, string> { ["subscribe"] = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(body)) });
        var legacyGet = CreateStream(_legacyFrames, cancellation.Token);
        var legacyStream = _hub.HandleSSEConnection(legacyGet);
        var initialStream = _hub.HandleSSEConnection(_initialGet);
        try
        {
            await WaitFor(() => !_legacyFrames.IsEmpty);
            var legacyId = ((JsonElement)_legacyFrames.First().Payload!).GetString()!;
            _post = Substitute.For<IHttpRequestContext>();
            _post.RequestServices.Returns(legacyGet.RequestServices);
            _post.ReadBodyAsJson(typeof(ObservableQuerySSESubscribeRequest), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<object?>(new ObservableQuerySSESubscribeRequest(legacyId, "denied", new ObservableQuerySubscriptionRequest("Example.Protected"), 4)));
            await _hub.HandleSSESubscribe(_post);
            await WaitFor(() => _initialFrames.Any(_ => _.Type == ObservableQueryHubMessageType.Unauthorized));
        }
        finally
        {
            await cancellation.CancelAsync();
            await Task.WhenAll(initialStream, legacyStream).WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact] void should_send_the_same_versioned_unauthorized_frame_without_data() =>
        _initialFrames.Skip(1).Select(_ => (_.Type, _.QueryId, _.Revision)).ShouldEqual(
            _legacyFrames.Skip(1).Select(_ => (_.Type, _.QueryId, _.Revision)));

    [Fact] void should_emit_only_an_unauthorized_frame_after_connected() =>
        _initialFrames.Skip(1).Select(_ => (_.Type, _.QueryId, _.Revision)).ShouldEqual([(ObservableQueryHubMessageType.Unauthorized, "denied", 4)]);

    [Fact] void should_send_a_null_payload_in_both_flows() =>
        _initialFrames.Skip(1).Concat(_legacyFrames.Skip(1)).All(_ => _.Payload is null).ShouldBeTrue();

    [Fact] void should_not_perform_the_protected_query() =>
        _queryPipeline.DidNotReceive().Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>());

    [Fact] void should_return_401_on_the_control_post() => _post.Received(1).SetStatusCode(401);

    [Fact] void should_leave_the_initial_stream_open_as_an_sse_response() => _initialGet.DidNotReceive().SetStatusCode(401);

    IHttpRequestContext CreateStream(ConcurrentQueue<ObservableQueryHubMessage> frames, CancellationToken cancellation)
    {
        var context = Substitute.For<IHttpRequestContext>();
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(cancellation);
        context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            frames.Enqueue(JsonSerializer.Deserialize<ObservableQueryHubMessage>(call.Arg<string>().AsSpan(6).Trim(), _arcOptions.Value.JsonSerializerOptions)!);
            _signals.Signal();
            return Task.CompletedTask;
        });
        return context;
    }
}
