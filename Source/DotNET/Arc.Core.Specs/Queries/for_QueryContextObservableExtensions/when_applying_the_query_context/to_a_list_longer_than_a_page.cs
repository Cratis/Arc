// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class to_a_list_longer_than_a_page : given.a_composed_list
{
    Row[][] _pages = [];
    int[] _totals = [];
    int _totalOfContext;

    async Task Because()
    {
        var rows = Numbered();
        var pages = new List<IEnumerable<Row>>();
        var totals = new List<int>();
        foreach (var page in new[] { 0, 1, 2 })
        {
            var context = ContextOf(new Paging(page, 20, true));
            var cut = await Cut(rows, context);
            pages.Add(cut);
            totals.Add(((IHaveTotalItems)cut).TotalItems!.Value);
            _totalOfContext = context.TotalItems;
        }

        _pages = [.. pages.Select(page => page.ToArray())];
        _totals = [.. totals];
    }

    [Fact] void should_fill_every_page() => _pages.Select(page => page.Length).ShouldEqual([20, 20, 5]);
    [Fact] void should_put_each_row_on_one_page() => _pages.SelectMany(page => page).Select(row => row.Number).Order().ShouldEqual(Enumerable.Range(1, Rows));
    [Fact] void should_state_every_row_as_the_total_of_every_page() => _totals.ShouldEqual([Rows, Rows, Rows]);
    [Fact] void should_publish_the_total_to_the_query_context() => _totalOfContext.ShouldEqual(Rows);
}
