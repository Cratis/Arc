// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class without_a_page_or_a_sorting : given.a_composed_list
{
    Row[] _source = [];
    Row[] _passed = [];
    Row[] _unknownField = [];
    int _total;

    async Task Because()
    {
        _source = [.. Numbered().Reverse()];
        var context = ContextOf(Paging.NotPaged);
        _passed = [.. await Cut(_source, context)];
        _total = context.TotalItems;
        _unknownField = [.. await Cut(_source, ContextOf(Paging.NotPaged, new Sorting("NotAField", SortDirection.Ascending)))];
    }

    [Fact] void should_pass_every_row_through_in_the_order_of_the_source() => _passed.ShouldEqual(_source);
    [Fact] void should_still_state_how_many_rows_there_are() => _total.ShouldEqual(Rows);
    [Fact] void should_sort_nothing_by_a_field_the_rows_do_not_have() => _unknownField.ShouldEqual(_source);
}
