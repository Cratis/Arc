// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Arc.Queries;

/// <summary>
/// Identifies observable collection results that can report paging metadata.
/// </summary>
internal static class ObservableQueryPaging
{
    /// <summary>
    /// Determines whether an observable result type represents a collection rather than a single value.
    /// </summary>
    /// <param name="elementType">The declared or runtime result type, or null for an absent value.</param>
    /// <returns>True for enumerable types other than strings.</returns>
    internal static bool ReportsPaging(Type? elementType) =>
        elementType is not null && elementType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(elementType);

    /// <summary>
    /// Captures the query's paging before the provider can update it for the next emission.
    /// </summary>
    /// <param name="context">The <see cref="QueryContext"/> of the subscription.</param>
    /// <returns>The paging at the time of capture.</returns>
    internal static PagingInfo Capture(QueryContext context) => new(context.Paging.Page, context.Paging.Size, context.TotalItems);

    /// <summary>
    /// Captures the paging of an emission, which can be older than the total the provider published last.
    /// </summary>
    /// <param name="data">The emitted value, or null for an absent value.</param>
    /// <param name="context">The <see cref="QueryContext"/> of the subscription.</param>
    /// <returns>The paging with the total the emission states, or the context's when it states none or application code assigned one.</returns>
    internal static PagingInfo CaptureFor(object? data, QueryContext context)
    {
        var total = context.Total;
        var totalItems = total.IsObserved && data is IHaveTotalItems { TotalItems: { } stated } ? stated : total.Value;
        return new(context.Paging.Page, context.Paging.Size, totalItems);
    }

    /// <summary>
    /// Selects the <see cref="PagingInfo"/> to report for an emitted value.
    /// </summary>
    /// <param name="data">The emitted value, or null for an absent value.</param>
    /// <param name="context">The <see cref="QueryContext"/> of the subscription.</param>
    /// <returns>The paging of the emission for collection results; otherwise <see cref="PagingInfo.NotPaged"/>.</returns>
    internal static PagingInfo PagingFor(object? data, QueryContext context) =>
        ReportsPaging(data?.GetType()) ? CaptureFor(data, context) : PagingInfo.NotPaged;
}
