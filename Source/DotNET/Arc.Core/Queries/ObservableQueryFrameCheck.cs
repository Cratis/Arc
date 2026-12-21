// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries;

#pragma warning disable MA0048, SA1649 // The file is named for the frame check.

/// <summary>
/// The result of checking whether a query result frame may be written.
/// </summary>
/// <param name="Refusal">The guard verdict that withheld the frame, or <see langword="null"/> when no guard refused it.</param>
internal readonly record struct ObservableQueryFrameOutcome(ObservableQueryEmissionVerdict? Refusal)
{
    /// <summary>
    /// No guard refused the frame. The transport may still have skipped the write.
    /// </summary>
    public static readonly ObservableQueryFrameOutcome Passed = new(null);

    /// <summary>
    /// Gets a value indicating whether a guard refused the frame.
    /// </summary>
    public bool IsRefused => Refusal is not null;
}
