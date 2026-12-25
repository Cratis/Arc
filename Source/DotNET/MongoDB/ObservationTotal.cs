// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The number of documents one observation has counted, kept apart from the total of the query it belongs to.
/// </summary>
/// <param name="context">The <see cref="QueryContext"/> the total is published to.</param>
/// <param name="ignoreQueryContext">Whether the observation neither counts nor publishes.</param>
/// <remarks>
/// Another observation of the same query, or application code, can write <see cref="QueryContext.TotalItems"/> at any
/// time, so an emission states this count rather than what the context holds. Used from the observation's own task only.
/// </remarks>
internal sealed class ObservationTotal(QueryContext context, bool ignoreQueryContext)
{
    /// <summary>
    /// Gets whether the observation counts its documents.
    /// </summary>
    public bool IsCounted => !ignoreQueryContext;

    /// <summary>
    /// Gets the observation's own count, or <see langword="null"/> when it does not count.
    /// </summary>
    public int? Count { get; private set; }

    /// <summary>
    /// Replaces the count with a fresh one and publishes it.
    /// </summary>
    /// <param name="count">The number of documents counted.</param>
    /// <returns>Whether the count differs from the observation's previous count or from the total of the query.</returns>
    public bool Recount(int count)
    {
        var hasMoved = count != Count || count != context.TotalItems;
        Count = count;
        context.PublishObservedTotal(count);
        return hasMoved;
    }

    /// <summary>
    /// Moves the count by the documents that entered or left the observation.
    /// </summary>
    /// <param name="delta">The number of documents to move by.</param>
    /// <remarks>
    /// A total the application assigned moves along but stays the application's, so it still applies to every emission.
    /// </remarks>
    public void MoveBy(int delta)
    {
        if (Count is not { } count)
        {
            return;
        }

        Count = count + delta;
        if (context.Total.IsObserved)
        {
            context.PublishObservedTotal(count + delta);
        }
        else
        {
            context.TotalItems += delta;
        }
    }
}
