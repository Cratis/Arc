// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;
using Cratis.Execution;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_QueryContextAwareSet.when_adding;

public class and_the_id_is_already_present : Specification
{
    [Theory]
    [InlineData(SortDirection.Ascending, 1, 3, true)]
    [InlineData(SortDirection.Descending, 3, 1, true)]
    [InlineData(SortDirection.Ascending, 2, 2, false)]
    [InlineData(SortDirection.Unspecified, 1, 3, false)]
    void should_report_the_replacement_and_preserve_the_requested_order(SortDirection direction, int oldValue, int newValue, bool moves)
    {
        var sorting = direction == SortDirection.Unspecified ? Sorting.None : new(nameof(SomeEntity.Value), direction);
        var set = CreateSet(sorting, Paging.NotPaged);
        var first = new SomeEntity(1, oldValue, "Before");
        var second = new SomeEntity(2, 2, "Other");
        set.InitializeWithEntities([first, second]);

        var replacement = first with { Value = newValue, Name = "After" };
        var changed = set.Add(replacement);

        changed.ShouldBeTrue();
        Assert.Equal<SomeEntity>(moves ? [second, replacement] : [replacement, second], set);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    void should_report_the_replacement_and_respect_the_boundary_of_a_full_page(int newValue, bool fitsOnPage)
    {
        var set = CreateSet(new(nameof(SomeEntity.Value), SortDirection.Ascending), new(0, 3, true));
        var first = new SomeEntity(1, 1, "Before");
        var second = new SomeEntity(2, 2, "Other");
        var last = new SomeEntity(3, 4, "Last");
        set.InitializeWithEntities([first, second, last]);

        var replacement = first with { Value = newValue };
        var changed = set.Add(replacement);

        changed.ShouldBeTrue();
        Assert.Equal<SomeEntity>(fitsOnPage ? [second, replacement, last] : [second, last], set);
    }

    static QueryContextAwareSet<SomeEntity> CreateSet(Sorting sorting, Paging paging) =>
        new(new QueryContext("[Test]", CorrelationId.New(), paging, sorting));

    record SomeEntity(int Id, int Value, string Name);
}
