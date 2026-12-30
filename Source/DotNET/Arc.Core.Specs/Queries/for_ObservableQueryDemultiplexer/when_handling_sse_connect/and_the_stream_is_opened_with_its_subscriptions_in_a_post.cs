// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_the_stream_is_opened_with_its_subscriptions_in_a_post : given.an_observable_query_demultiplexer
{
    readonly BehaviorSubject<IEnumerable<string>> _orders = new(["first order"]);
    readonly BehaviorSubject<IEnumerable<string>> _customers = new(["first customer"]);
    readonly List<ObservableQueryHubMessage> _frames = [];

    void Establish()
    {
        // The POST needs no opt-in: only the GET that carries a subscription does.
        _arcOptions.Value.Query.SingleRequestSubscribe = false;
        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var result = QueryResult.Success(CorrelationId.New());
                result.Data = call.Arg<FullyQualifiedQueryName>().Value == "Example.Orders" ? _orders : _customers;
                return Task.FromResult(result);
            });
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var bothFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var update = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = Substitute.For<IHttpRequestContext>();
        context.Method.Returns("POST");
        context.Headers.Returns(new Dictionary<string, string> { ["Content-Type"] = "application/json; charset=utf-8" });
        context.Query.Returns(new Dictionary<string, string>());
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(cancellation.Token);
        context.ReadBodyAsJson(typeof(ObservableQueryDemultiplexer.SseStreamBody), Arg.Any<CancellationToken>())
            .Returns(new ObservableQueryDemultiplexer.SseStreamBody(
            [
                new("orders", new ObservableQuerySubscriptionRequest("Example.Orders"), 3),
                new("customers", new ObservableQuerySubscriptionRequest("Example.Customers"), 4),
            ]));
        context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var frame = JsonSerializer.Deserialize<ObservableQueryHubMessage>(call.Arg<string>().AsSpan(6).Trim(), _arcOptions.Value.JsonSerializerOptions)!;
            lock (_frames)
            {
                _frames.Add(frame);
                var results = _frames.Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult).Select(Data).ToArray();
                if (results.Contains("first order") && results.Contains("first customer")) bothFirst.TrySetResult();
                if (results.Contains("second order")) update.TrySetResult();
            }

            return Task.CompletedTask;
        });

        var connection = _hub.HandleSSEConnection(context);
        try
        {
            await bothFirst.Task.WaitAsync(cancellation.Token);
            _orders.OnNext(["second order"]);
            await update.Task.WaitAsync(cancellation.Token);
        }
        finally
        {
            await cancellation.CancelAsync();
            await connection.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact] void should_say_it_is_connected_before_any_result() => _frames[0].Type.ShouldEqual(ObservableQueryHubMessageType.Connected);

    [Fact] void should_stream_every_result_of_the_first_subscription() =>
        Results("orders").Select(Data).ShouldEqual(["first order", "second order"]);

    [Fact] void should_stream_the_result_of_the_second_subscription() =>
        Results("customers").Select(Data).ShouldEqual(["first customer"]);

    [Fact] void should_tag_each_result_with_the_revision_of_its_subscription() =>
        (Results("orders").All(_ => _.Revision == 3) && Results("customers").All(_ => _.Revision == 4)).ShouldBeTrue();

    void Destroy()
    {
        _orders.Dispose();
        _customers.Dispose();
    }

    IEnumerable<ObservableQueryHubMessage> Results(string queryId) =>
        _frames.Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult && _.QueryId == queryId);

    static string? Data(ObservableQueryHubMessage frame) => ((JsonElement)frame.Payload!).GetProperty("data")[0].GetString();
}
