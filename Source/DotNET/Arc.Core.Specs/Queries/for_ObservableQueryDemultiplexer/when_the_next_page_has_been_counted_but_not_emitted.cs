// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Http;
using Cratis.Arc.Queries.given;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer;

public class when_the_next_page_has_been_counted_but_not_emitted : given.an_observable_query_demultiplexer
{
    readonly TaskCompletionSource<QueryResult> _delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    QueryResult _result;

    async Task Because()
    {
        var queryContext = new QueryContext("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None);
        using var subject = new BehaviorSubject<IEnumerable<string>>([]);
        PageProvider.Emit(subject, queryContext, 31, "current");
        PageProvider.Count(queryContext, 47);

        using var subscription = _hub.SubscribeToStreamingData(
            new ObservableQuerySubscriptionContext(
                Substitute.For<IHttpRequestContext>(),
                "query-1",
                PagingInfo.NotPaged,
                "full",
                queryContext.CorrelationId,
                new ObservableQuerySubscriptionIdentity("[TestApp].[TestQuery]", QueryArguments.Empty, null),
                (result, _) =>
                {
                    _delivered.TrySetResult(result);
                    return Task.CompletedTask;
                },
                (_, _, _) => Task.CompletedTask,
                (_, _, _) => Task.CompletedTask,
                () => { },
                queryContext,
                CancellationToken.None),
            subject);

        _result = await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_send_the_replayed_page_with_its_own_total() => _result.Paging.ShouldEqual(new PagingInfo(2, 10, 31));
}
