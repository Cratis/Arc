// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

/// <summary>
/// Clients of 25.94.0 and 25.94.1 send one subscription as the body itself, and keep working against this server.
/// </summary>
public class and_a_post_carries_one_subscription_as_its_body : given.an_observable_query_demultiplexer
{
    readonly BehaviorSubject<IEnumerable<string>> _source = new(["first"]);
    readonly List<ObservableQueryHubMessage> _frames = [];

    void Establish() =>
        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var result = QueryResult.Success(CorrelationId.New());
                result.Data = _source;
                return Task.FromResult(result);
            });

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = Substitute.For<IHttpRequestContext>();
        context.Method.Returns("POST");
        context.Headers.Returns(new Dictionary<string, string> { ["Content-Type"] = "application/json" });
        context.Query.Returns(new Dictionary<string, string>());
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(cancellation.Token);
        context.ReadBodyAsJson(typeof(ObservableQueryDemultiplexer.SseStreamBody), Arg.Any<CancellationToken>())
            .Returns(new ObservableQueryDemultiplexer.SseStreamBody(QueryId: "query", Request: new ObservableQuerySubscriptionRequest("Example.Query"), Revision: 3));
        context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var frame = JsonSerializer.Deserialize<ObservableQueryHubMessage>(call.Arg<string>().AsSpan(6).Trim(), _arcOptions.Value.JsonSerializerOptions)!;
            _frames.Add(frame);
            if (frame.Type == ObservableQueryHubMessageType.QueryResult) first.TrySetResult();
            return Task.CompletedTask;
        });

        var connection = _hub.HandleSSEConnection(context);
        try
        {
            await first.Task.WaitAsync(cancellation.Token);
        }
        finally
        {
            await cancellation.CancelAsync();
            await connection.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact] void should_tell_the_client_the_stream_carries_its_subscription() => _frames[0].SupportsSingleRequestSubscribe.ShouldBeTrue();

    [Fact] void should_stream_the_result_tagged_with_its_revision() =>
        _frames.Single(_ => _.Type == ObservableQueryHubMessageType.QueryResult).Revision.ShouldEqual(3);

    void Destroy() => _source.Dispose();
}
