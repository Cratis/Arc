// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Queries.given;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryHttp;

public class when_the_next_page_has_been_counted_but_not_emitted : given.a_request
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task should_return_the_current_page_with_its_own_total(bool waitForFirstResult, bool hasRequest)
    {
        var context = new QueryContext("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None);
        using var subject = new BehaviorSubject<IEnumerable<string>>([]);
        PageProvider.Emit(subject, context, 31, "current");
        PageProvider.Count(context, 47);
        var options = new ObservableQueryHttpOptions(waitForFirstResult, TimeSpan.FromSeconds(5));

        var response = hasRequest
            ? await ObservableQueryHttp.CreateResponse(context, subject, options, _request)
            : await ObservableQueryHttp.CreateResponse(context, subject, options, CancellationToken.None);

        response.Result.Paging.ShouldEqual(new PagingInfo(2, 10, 31));
    }
}
