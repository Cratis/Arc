// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_connect;

public class and_initial_subscriptions_arrive_on_two_replicas : given.an_observable_query_demultiplexer
{
    readonly BehaviorSubject<IEnumerable<string>> _firstSource = new(["first"]);
    readonly BehaviorSubject<IEnumerable<string>> _secondSource = new(["second"]);
    ObservableQueryHubMessage[] _firstFrames;
    ObservableQueryHubMessage[] _secondFrames;
    ObservableQueryDemultiplexer _secondHub;

    void Establish()
    {
        var firstHub = _hub;
        UseServiceProvider(_serviceProvider);
        _secondHub = _hub;
        _hub = firstHub;

        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var result = QueryResult.Success(CorrelationId.New());
                result.Data = Equals(call.Arg<QueryArguments>()["replica"], "first") ? _firstSource : _secondSource;
                return Task.FromResult(result);
            });
    }

    async Task Because()
    {
        var results = await Task.WhenAll(ReadSubscription(_hub, _firstSource, "first"), ReadSubscription(_secondHub, _secondSource, "second"));
        _firstFrames = results[0];
        _secondFrames = results[1];
    }

    [Fact] void should_advertise_single_request_subscribe_on_each_stream() =>
        (_firstFrames[0].SupportsSingleRequestSubscribe && _secondFrames[0].SupportsSingleRequestSubscribe).ShouldBeTrue();

    [Fact] void should_assign_distinct_connection_identifiers() =>
        ((JsonElement)_firstFrames[0].Payload!).GetString().ShouldNotEqual(((JsonElement)_secondFrames[0].Payload!).GetString());

    [Fact] void should_stream_an_update_on_each_replica_without_a_post() =>
        _firstFrames.Concat(_secondFrames).Where(_ => _.Type == ObservableQueryHubMessageType.QueryResult).Select(ResultData)
            .ShouldEqual(["first", "first-updated", "second", "second-updated"]);

    [Fact] void should_include_the_requested_revision_on_each_result() =>
        (_firstFrames[^1].Revision == 7 && _secondFrames[^1].Revision == 7).ShouldBeTrue();

    void Destroy()
    {
        _firstSource.Dispose();
        _secondSource.Dispose();
    }

    static string? ResultData(ObservableQueryHubMessage frame) => ((JsonElement)frame.Payload!).GetProperty("data")[0].GetString();

    async Task<ObservableQueryHubMessage[]> ReadSubscription(ObservableQueryDemultiplexer hub, BehaviorSubject<IEnumerable<string>> source, string replica)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var context = Substitute.For<IHttpRequestContext>();
        var firstResult = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var update = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var frames = new List<ObservableQueryHubMessage>();
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            connectionId = "ignored",
            queryId = "same-query-id",
            revision = 7,
            request = new { queryName = "Example.Query", arguments = new { replica } }
        });
        context.Query.Returns(new Dictionary<string, string> { ["subscribe"] = Base64Url.EncodeToString(json) });
        context.RequestServices.Returns(Substitute.For<IServiceProvider>());
        context.RequestAborted.Returns(cancellation.Token);
        context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var frame = JsonSerializer.Deserialize<ObservableQueryHubMessage>(call.Arg<string>().AsSpan(6).Trim(), _arcOptions.Value.JsonSerializerOptions)!;
            frames.Add(frame);
            if (frame.Type == ObservableQueryHubMessageType.QueryResult)
            {
                if (ResultData(frame) == replica)
                {
                    firstResult.TrySetResult();
                }
                else if (ResultData(frame) == $"{replica}-updated")
                {
                    update.TrySetResult();
                }
            }

            return Task.CompletedTask;
        });

        var connection = hub.HandleSSEConnection(context);
        try
        {
            await firstResult.Task.WaitAsync(cancellation.Token);
            source.OnNext([$"{replica}-updated"]);
            await update.Task.WaitAsync(cancellation.Token);
        }
        finally
        {
            await cancellation.CancelAsync();
            await connection.WaitAsync(TimeSpan.FromSeconds(10));
        }
        return [.. frames];
    }
}
