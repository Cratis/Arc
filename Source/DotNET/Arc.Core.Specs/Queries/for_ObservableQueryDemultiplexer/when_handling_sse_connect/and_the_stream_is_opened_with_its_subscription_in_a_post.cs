// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_the_stream_is_opened_with_its_subscription_in_a_post : given.an_observable_query_demultiplexer
{
    readonly BehaviorSubject<IEnumerable<string>> _source = new(["first"]);
    readonly List<ObservableQueryHubMessage> _frames = [];

    void Establish()
    {
        // The POST needs no opt-in: only the GET that carries a subscription does.
        _arcOptions.Value.Query.SingleRequestSubscribe = false;
        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var result = QueryResult.Success(CorrelationId.New());
                result.Data = _source;
                return Task.FromResult(result);
            });
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var update = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = Substitute.For<IHttpRequestContext>();
        context.Method.Returns("POST");
        context.Headers.Returns(new Dictionary<string, string> { ["Content-Type"] = "application/json; charset=utf-8" });
        context.Query.Returns(new Dictionary<string, string>());
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(cancellation.Token);
        context.ReadBodyAsJson(typeof(ObservableQueryDemultiplexer.InitialSseSubscription), Arg.Any<CancellationToken>())
            .Returns(new ObservableQueryDemultiplexer.InitialSseSubscription("query", new ObservableQuerySubscriptionRequest("Example.Query"), 3));
        context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var frame = JsonSerializer.Deserialize<ObservableQueryHubMessage>(call.Arg<string>().AsSpan(6).Trim(), _arcOptions.Value.JsonSerializerOptions)!;
            _frames.Add(frame);
            if (frame.Type == ObservableQueryHubMessageType.QueryResult)
            {
                (Data(frame) == "first" ? first : update).TrySetResult();
            }

            return Task.CompletedTask;
        });

        var connection = _hub.HandleSSEConnection(context);
        try
        {
            await first.Task.WaitAsync(cancellation.Token);
            _source.OnNext(["second"]);
            await update.Task.WaitAsync(cancellation.Token);
        }
        finally
        {
            await cancellation.CancelAsync();
            await connection.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact] void should_advertise_that_the_stream_carries_its_subscription() => _frames[0].SupportsSingleRequestSubscribe.ShouldBeTrue();

    [Fact] void should_stream_every_result_of_the_subscription() =>
        _frames.Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult).Select(Data).ShouldEqual(["first", "second"]);

    [Fact] void should_tag_each_result_with_the_requested_revision() =>
        _frames.Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult).All(_ => _.QueryId == "query" && _.Revision == 3).ShouldBeTrue();

    void Destroy() => _source.Dispose();

    static string? Data(ObservableQueryHubMessage frame) => ((JsonElement)frame.Payload!).GetProperty("data")[0].GetString();
}
