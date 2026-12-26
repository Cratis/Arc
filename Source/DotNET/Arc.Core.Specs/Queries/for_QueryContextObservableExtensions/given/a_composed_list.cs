// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Concepts;
using Cratis.Execution;

namespace Cratis.Arc.Queries.for_QueryContextObservableExtensions.given;

public abstract class a_composed_list : Specification
{
    protected const int Rows = 45;

    public record RowName(string Value) : ConceptAs<string>(Value);

    public record Row(Guid Id, RowName Name, int Number);

    protected static Row[] Numbered(int count = Rows, Func<int, string>? name = null) =>
        [.. Enumerable.Range(1, count).Select(number => new Row(new(number, 0, 0, new byte[8]), new(name?.Invoke(number) ?? $"Row {number:000}"), number))];

    protected static QueryContext ContextOf(Paging paging, Sorting? sorting = null) =>
        new("TestQuery", CorrelationId.New(), paging, sorting ?? Sorting.None);

    protected static async Task<IEnumerable<Row>> Cut(IEnumerable<Row> rows, QueryContext context, IComparer<string>? text = null) =>
        await Observable.Return(rows).ApplyQueryContext(context, text).FirstAsync();
}
