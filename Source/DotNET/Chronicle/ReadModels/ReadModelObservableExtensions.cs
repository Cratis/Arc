// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.ReadModels;

/// <summary>
/// Extension methods for observable queries over read models that hold protected values.
/// </summary>
public static class ReadModelObservableExtensions
{
    const int MaximumConcurrentReleases = 16;

    /// <summary>
    /// Releases (decrypts) the protected values of every row, so that what comes next in the query, a <c>Where</c> over a name or a sort by it, sees the value a person reads.
    /// </summary>
    /// <typeparam name="T">The type of the rows.</typeparam>
    /// <param name="source">The rows as they are stored, kept current. Observe the collection with <c>ignoreQueryContext: true</c> so that they are the whole list.</param>
    /// <param name="readModels">The <see cref="IReadModels"/> that releases them.</param>
    /// <returns>The rows with every protected value readable, kept current. A newer emission replaces one that is still being released.</returns>
    /// <remarks>
    /// <para>
    /// A collection that is observed with <c>Observe()</c> is paged and sorted by the database, which holds the encrypted value, so a search or a sort by a protected field cannot be
    /// done there, and Arc releases the rows only after the page is cut. A list that is searched or sorted by such a field is therefore read whole, released here, narrowed,
    /// and then cut with <see cref="Queries.QueryContextObservableExtensions.ApplyQueryContext{T}"/>. The list is held in memory, released again whenever the stored rows change.
    /// </para>
    /// <para>
    /// The rows are released one by one, a limited number at a time, as Arc releases them when they leave a query. The rows are remembered as released, so
    /// <see cref="ReadModelInterceptor{TReadModel}"/> does not release them a second time when they are served.
    /// </para>
    /// </remarks>
    public static IObservable<IEnumerable<T>> ReleaseProtected<T>(this IObservable<IEnumerable<T>> source, IReadModels readModels)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(readModels);

        return source.Select(rows => Observable.FromAsync(cancellationToken => Release(rows, readModels, cancellationToken))).Switch();
    }

    static async Task<IEnumerable<T>> Release<T>(IEnumerable<T> rows, IReadModels readModels, CancellationToken cancellationToken)
        where T : class
    {
        using var gate = new SemaphoreSlim(MaximumConcurrentReleases);
        return await Task.WhenAll(rows.Select(async row =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                var instance = await readModels.Release(row);
                ReleasedReadModels.Remember(instance);
                return instance;
            }
            finally
            {
                gate.Release();
            }
        }));
    }
}
