// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;

namespace Cratis.Arc.Queries.for_ObservableQueryPaging;

public class when_capturing_paging_for_an_emission : Specification
{
    QueryContext _context;
    PagingInfo _withoutStatedTotal;
    PagingInfo _firstEmpty;
    PagingInfo _secondEmpty;
    PagingInfo _withAssignedTotal;

    void Establish() => _context = new("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None);

    void Because()
    {
        var first = new ObservedCollection<string>([], null) { TotalItems = 31 };
        var second = new ObservedCollection<string>([], null) { TotalItems = 32 };
        _context.PublishObservedTotal(47);
        _withoutStatedTotal = ObservableQueryPaging.CaptureFor(Array.Empty<string>(), _context);
        _firstEmpty = ObservableQueryPaging.CaptureFor(first, _context);
        _secondEmpty = ObservableQueryPaging.CaptureFor(second, _context);

        _context.TotalItems = 5;
        _withAssignedTotal = ObservableQueryPaging.CaptureFor(first, _context);
    }

    [Fact] void should_use_the_total_of_the_context_when_the_emission_states_none() => _withoutStatedTotal.TotalItems.ShouldEqual(47L);
    [Fact] void should_use_the_total_of_the_first_empty_emission() => _firstEmpty.TotalItems.ShouldEqual(31L);
    [Fact] void should_use_the_total_of_the_second_empty_emission() => _secondEmpty.TotalItems.ShouldEqual(32L);
    [Fact] void should_use_the_total_application_code_assigned() => _withAssignedTotal.TotalItems.ShouldEqual(5L);
}
