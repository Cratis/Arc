// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class with_a_text_comparer : given.a_composed_list
{
    int[] _asRead = [];
    int[] _byDefault = [];

    async Task Because()
    {
        var rows = Numbered(12, number => $"Unit {number}");
        var sorting = new Sorting("Name", SortDirection.Ascending);
        var numeric = CultureInfo.InvariantCulture.CompareInfo;
        _asRead = [.. (await Cut(rows, ContextOf(Paging.NotPaged, sorting), Comparer<string>.Create((one, other) => numeric.Compare(one, other, CompareOptions.NumericOrdering)))).Select(row => row.Number)];
        _byDefault = [.. (await Cut(rows, ContextOf(Paging.NotPaged, sorting), Comparer<string>.Create(string.CompareOrdinal))).Select(row => row.Number)];
    }

    [Fact] void should_order_the_names_the_way_the_comparer_reads_them() => _asRead.ShouldEqual(Enumerable.Range(1, 12));
    [Fact] void should_use_the_comparer_it_is_given() => _byDefault.ShouldEqual([1, 10, 11, 12, 2, 3, 4, 5, 6, 7, 8, 9]);
}
