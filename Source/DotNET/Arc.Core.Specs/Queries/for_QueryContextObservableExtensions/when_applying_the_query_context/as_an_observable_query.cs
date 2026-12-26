// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.when_applying_the_query_context;

public class as_an_observable_query : given.a_composed_list
{
    ISubject<IEnumerable<Row>> _subject;
    Exception _pushed;

    void Because()
    {
        _subject = Observable.Return<IEnumerable<Row>>([]).ApplyQueryContext(ContextOf(Paging.NotPaged));
        _pushed = Catch.Exception(() => _subject.OnNext([]));
    }

    [Fact] void should_be_the_subject_an_observable_query_returns() => _subject.ShouldNotBeNull();
    [Fact] void should_refuse_to_be_pushed_into() => _pushed.ShouldBeOfExactType<NotSupportedException>();
}
