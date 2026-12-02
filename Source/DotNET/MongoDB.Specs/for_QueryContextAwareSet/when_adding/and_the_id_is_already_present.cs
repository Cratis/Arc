// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;
using MongoDB.Driver;
using SortDirection = Cratis.Arc.Queries.SortDirection;

namespace Cratis.Arc.MongoDB.for_QueryContextAwareSet.when_adding;

public class and_the_id_is_already_present : Specification
{
    [Theory]
    [InlineData(SortDirection.Ascending, 1, 3, true)]
    [InlineData(SortDirection.Descending, 3, 1, true)]
    [InlineData(SortDirection.Ascending, 2, 2, false)]
    [InlineData(SortDirection.Unspecified, 1, 3, false)]
    void should_report_the_replacement_and_preserve_the_requested_order(SortDirection direction, int oldValue, int newValue, bool moves)
    {
        var sorting = direction == SortDirection.Unspecified ? Sorting.None : new(nameof(SomeDocument.Value), direction);
        var set = new QueryContextAwareSet<SomeDocument>(QueryContextBuilder.New().WithSorting(sorting).Build());
        var first = new SomeDocument(1, oldValue, "Before");
        var second = new SomeDocument(2, 2, "Other");
        set.Add(first);
        set.Add(second);

        var replacement = first with { Value = newValue, Name = "After" };
        var changed = set.Add(replacement);

        changed.ShouldBeTrue();
        Assert.Equal<SomeDocument>(moves ? [second, replacement] : [replacement, second], set);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    void should_report_the_replacement_and_respect_the_boundary_of_a_full_page(int newValue, bool fitsOnPage)
    {
        var set = new QueryContextAwareSet<SomeDocument>(QueryContextBuilder.New()
            .WithSorting(new(nameof(SomeDocument.Value), SortDirection.Ascending))
            .WithPageSize(3)
            .Build());
        var first = new SomeDocument(1, 1, "Before");
        var second = new SomeDocument(2, 2, "Other");
        var last = new SomeDocument(3, 4, "Last");
        set.Add(first);
        set.Add(second);
        set.Add(last);

        var replacement = first with { Value = newValue };
        var changed = set.Add(replacement);

        changed.ShouldBeTrue();
        Assert.Equal<SomeDocument>(fitsOnPage ? [second, replacement, last] : [second, last], set);
    }

    record SomeDocument(int Id, int Value, string Name);
}
