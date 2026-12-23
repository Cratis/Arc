// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryHttp;

public class when_first_emissions_arrive_together : given.a_request
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_return_the_first_page_with_its_own_paging(bool hasRequest)
    {
        var context = new QueryContext("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None);
        var observable = Observable.Create<int[]>(observer =>
        {
            context.TotalItems = 31;
            observer.OnNext([1]);
            context.TotalItems = 47;
            observer.OnNext([2]);
            return Disposable.Empty;
        });
        var options = new ObservableQueryHttpOptions(true, TimeSpan.FromSeconds(5));

        var response = hasRequest
            ? await ObservableQueryHttp.CreateResponse(context, observable, options, _request)
            : await ObservableQueryHttp.CreateResponse(context, observable, options, CancellationToken.None);

        (Data: ((System.Collections.IEnumerable)response.Result.Data).Cast<int>().Single(), response.Result.Paging)
            .ShouldEqual((1, new PagingInfo(2, 10, 31)));
    }
}
