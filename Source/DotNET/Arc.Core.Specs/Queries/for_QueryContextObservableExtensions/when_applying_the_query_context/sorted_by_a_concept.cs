// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class sorted_by_a_concept : given.a_composed_list
{
    int[] _descending = [];
    int[] _ascendingByFieldInOtherCase = [];

    async Task Because()
    {
        var rows = Numbered();
        _descending = [.. (await Cut(rows, ContextOf(new Paging(0, 3, true), new Sorting("Name", SortDirection.Descending)))).Select(row => row.Number)];
        _ascendingByFieldInOtherCase = [.. (await Cut(rows, ContextOf(new Paging(2, 3, true), new Sorting("name", SortDirection.Ascending)))).Select(row => row.Number)];
    }

    [Fact] void should_sort_the_whole_list_and_not_a_page_of_it() => _descending.ShouldEqual([45, 44, 43]);
    [Fact] void should_find_the_field_whatever_its_case_and_cut_the_page_after_sorting() => _ascendingByFieldInOtherCase.ShouldEqual([7, 8, 9]);
}
