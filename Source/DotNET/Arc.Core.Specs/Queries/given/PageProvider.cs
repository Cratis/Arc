// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.given;

/// <summary>
/// Publishes pages the way Arc's own observable providers do: it counts first and emits the page afterwards, so a spec
/// can act while the total is ahead of the page.
/// </summary>
public static class PageProvider
{
    public static void Emit(IObserver<IEnumerable<string>> observer, QueryContext context, int total, params string[] rows) =>
        observer.OnNext(PageOf(context, total, rows));

    public static IEnumerable<string> PageOf(QueryContext context, int total, params string[] rows)
    {
        Count(context, total);
        return new ObservedCollection<string>(rows, null) { TotalItems = total };
    }

    public static void Count(QueryContext context, int total) => context.PublishObservedTotal(total);
}
