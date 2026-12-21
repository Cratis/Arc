// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;

namespace Cratis.Arc.Queries;

/// <summary>
/// The result of checking whether a query result frame may be written.
/// </summary>
/// <param name="Refusal">The guard verdict that withheld the frame, or <see langword="null"/> when no guard refused it.</param>
/// <param name="CheckError">A check failure to rethrow after releasing the write lock.</param>
internal readonly record struct ObservableQueryFrameOutcome(ObservableQueryEmissionVerdict? Refusal, ExceptionDispatchInfo? CheckError = null)
{
    /// <summary>
    /// No check failed or refused the frame. The transport may still have skipped the write.
    /// </summary>
    public static readonly ObservableQueryFrameOutcome Passed = new(null);

    /// <summary>
    /// Gets a value indicating whether a guard refused the frame.
    /// </summary>
    public bool IsRefused => Refusal is not null;

    /// <summary>
    /// Gets a value indicating whether the check permits the frame to be written.
    /// </summary>
    public bool CanWrite => Refusal is null && CheckError is null;
}
