// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Http;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer;

public class when_emissions_overlap : given.an_observable_query_demultiplexer
{
    readonly TaskCompletionSource _intercepting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<QueryResult> _results = [];
    QueryContext _queryContext;

    void Establish()
    {
        _queryContext = new("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None);
        _readModelInterceptors.Intercept(Arg.Any<Type>(), Arg.Any<IEnumerable<object>>(), Arg.Any<IServiceProvider>())
            .Returns(async call =>
            {
                if (_intercepting.TrySetResult())
                {
                    await _release.Task;
                }

                return call.ArgAt<IEnumerable<object>>(1);
            });
    }

    async Task Because()
    {
        using var subject = new Subject<IEnumerable<string>>();
        using var subscription = _hub.SubscribeToStreamingData(
            new ObservableQuerySubscriptionContext(
                Substitute.For<IHttpRequestContext>(),
                "query-1",
                PagingInfo.NotPaged,
                "full",
                _queryContext.CorrelationId,
                new ObservableQuerySubscriptionIdentity("[TestApp].[TestQuery]", QueryArguments.Empty, null),
                (result, _) =>
                {
                    _results.Add(result);
                    if (_results.Count == 3)
                    {
                        _delivered.TrySetResult();
                    }

                    return Task.CompletedTask;
                },
                (_, _, _) => Task.CompletedTask,
                (_, _, _) => Task.CompletedTask,
                () => { },
                _queryContext,
                CancellationToken.None),
            subject);

        try
        {
            _queryContext.TotalItems = 31;
            subject.OnNext(["first"]);
            await _intercepting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _queryContext.TotalItems = 47;
            subject.OnNext(["second"]);
            _queryContext.TotalItems = 53;
            subject.OnNext(["third"]);
        }
        finally
        {
            _release.TrySetResult();
        }

        await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_keep_the_total_for_the_page_in_interception() => TotalFor("first").ShouldEqual(31L);
    [Fact] void should_keep_the_total_for_the_page_waiting_for_the_gate() => TotalFor("second").ShouldEqual(47L);
    [Fact] void should_send_the_new_total_for_the_latest_page() => TotalFor("third").ShouldEqual(53L);

    long TotalFor(string item) => _results.Single(result => ((IEnumerable<object>)result.Data).Single().Equals(item)).Paging.TotalItems;
}
