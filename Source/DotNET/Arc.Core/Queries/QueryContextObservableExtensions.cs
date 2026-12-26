// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace Cratis.Arc.Queries;

/// <summary>
/// Extension methods for observable queries whose rows are not read from a single collection observation.
/// </summary>
public static class QueryContextObservableExtensions
{
    /// <summary>
    /// Applies the sorting and the page of a <see cref="QueryContext"/> to rows that were put together by the query itself, and states how many rows there were.
    /// </summary>
    /// <typeparam name="T">The type of the rows.</typeparam>
    /// <param name="source">The rows, kept current. Every emission is the whole list that matches, after any narrowing or composing the query does.</param>
    /// <param name="queryContext">The <see cref="QueryContext"/> of the query: the page and the sorting that were asked for.</param>
    /// <param name="textComparer">Optional way to order text, for names read by a person (numbers in order, a culture's alphabet). The default orders text by the current culture.</param>
    /// <returns>The rows of the page, kept current, as the <see cref="ISubject{T}"/> an observable query returns. Each emission states its own total, the number of rows it was given, so a client that is slower than the source is told the count that belongs to what it received.</returns>
    /// <remarks>
    /// <para>
    /// Observing a collection with <c>Observe()</c> pages, sorts and counts in the database. Use this when the rows cannot be: a list composed from several sources,
    /// a projection of a collection, or a list that is narrowed by something other than a database filter. The collections it is made from are observed with
    /// <c>ignoreQueryContext: true</c>, so that they are read whole. The whole list is therefore held in memory and sorted again on every change; for a collection that can grow
    /// large, narrow it with a filter in <c>Observe()</c> instead.
    /// </para>
    /// <para>
    /// The rows are sorted by the property of <see cref="Sorting.Field"/>, found by name regardless of case; a concept is sorted by its value, and a field the rows do not have
    /// sorts nothing. Rows that sort alike are ordered by their <c>Id</c>, found the way <see cref="ChangeSetComputor"/> finds it, so a row is never on two pages or on none.
    /// With no sorting asked for, a paged list is ordered by <c>Id</c> and a list that is not paged keeps the order of the source. Without a page asked for, every row is passed through.
    /// </para>
    /// </remarks>
    public static ISubject<IEnumerable<T>> ApplyQueryContext<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        this IObservable<IEnumerable<T>> source,
        QueryContext queryContext,
        IComparer<string>? textComparer = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(queryContext);

        var order = new RowOrder<T>(queryContext.Sorting, textComparer);
        return new ReadOnlySubject<IEnumerable<T>>(source.Select(rows => (IEnumerable<T>)Cut(rows, queryContext, order)));
    }

    static ObservedCollection<T> Cut<T>(IEnumerable<T> rows, QueryContext queryContext, RowOrder<T> order)
    {
        var all = rows.ToArray();
        var paging = queryContext.Paging;
        var sorted = order.Sorted(all, paging.IsPaged);

        // A page size that is not positive is read as one, as when the database cuts the page.
        var page = paging.IsPaged ? sorted.Skip(paging.Skip).Take(Math.Max(1, paging.Size)) : sorted;
        queryContext.PublishObservedTotal(all.Length);
        return new([.. page], null) { TotalItems = all.Length };
    }
}
