// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class and_the_source_changes : given.a_composed_list
{
    readonly List<(int Rows, int Total)> _emissions = [];
    QueryContext _context;

    void Establish() => _context = ContextOf(new Paging(0, 20, true), new Sorting("Number", SortDirection.Descending));

    void Because()
    {
        var source = new Subject<IEnumerable<Row>>();
        using var subscription = source.ApplyQueryContext(_context).Subscribe(rows => _emissions.Add((rows.Count(), ((IHaveTotalItems)rows).TotalItems!.Value)));
        source.OnNext(Numbered(30));
        source.OnNext(Numbered(10));
    }

    [Fact] void should_cut_every_emission() => _emissions.Select(emission => emission.Rows).ShouldEqual([20, 10]);
    [Fact] void should_state_the_total_each_emission_was_given() => _emissions.Select(emission => emission.Total).ShouldEqual([30, 10]);
    [Fact] void should_publish_the_latest_total_to_the_context() => _context.TotalItems.ShouldEqual(10);
}
