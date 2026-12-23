// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries;

/// <summary>
/// Defines a collection emitted by an observable query that states the total it was read with.
/// </summary>
/// <remarks>
/// <see cref="QueryContext.TotalItems"/> already describes the next emission while a provider is still reading it. A
/// reader of an earlier emission takes the total from the emission instead.
/// </remarks>
internal interface IHaveTotalItems
{
    /// <summary>
    /// Gets the total number of items in the query, or <see langword="null"/> when the emission does not state one.
    /// </summary>
    int? TotalItems { get; }
}
