// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries;

/// <summary>
/// The total of a query together with who published it.
/// </summary>
/// <param name="Value">The total number of items.</param>
/// <param name="IsObserved">Whether an observation that also states the total on its emissions published it, rather than application code assigning it.</param>
/// <remarks>
/// Immutable, so a reader sees a total and its origin from the same write without a lock.
/// </remarks>
internal sealed record QueryTotal(int Value, bool IsObserved)
{
    /// <inheritdoc/>
    /// <remarks>The origin is not part of the containing <see cref="QueryContext"/>'s value equality.</remarks>
    public bool Equals(QueryTotal? other) => other is not null && other.Value == Value;

    /// <inheritdoc/>
    public override int GetHashCode() => Value;
}
