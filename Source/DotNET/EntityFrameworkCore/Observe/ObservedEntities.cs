// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using Cratis.Arc.Queries;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// One emission of an observed set of entities, together with the total it was read with.
/// </summary>
/// <param name="entities">The entities in the emission.</param>
/// <param name="totalItems">The total counted for the emission, or <see langword="null"/> when the observation does not count.</param>
/// <typeparam name="TEntity">Type of entity observed.</typeparam>
/// <remarks>
/// A <see cref="ReadOnlyCollection{T}"/> rather than an <see cref="ObservedCollection{TDocument}"/>, so subscribers can
/// keep using an emission as an <see cref="IList{T}"/>.
/// </remarks>
internal sealed class ObservedEntities<TEntity>(IList<TEntity> entities, int? totalItems) : ReadOnlyCollection<TEntity>(entities), IHaveTotalItems
{
    /// <inheritdoc/>
    public int? TotalItems { get; } = totalItems;
}
