// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class sorted_by_a_field_that_rows_share : given.a_composed_list
{
    int[] _numbers = [];

    async Task Because()
    {
        var rows = Numbered(name: _ => "Same name");
        var pages = new List<int>();
        foreach (var page in new[] { 0, 1, 2 })
        {
            pages.AddRange((await Cut(rows, ContextOf(new Paging(page, 20, true), new Sorting("Name", SortDirection.Descending)))).Select(row => row.Number));
        }

        _numbers = [.. pages];
    }

    [Fact] void should_order_the_rows_by_their_identity_so_none_is_on_two_pages_or_on_none() => _numbers.ShouldEqual(Enumerable.Range(1, Rows));
}
