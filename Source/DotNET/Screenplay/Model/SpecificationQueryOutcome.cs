// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents an explicit expectation for the outcome of a query.
/// </summary>
public abstract record SpecificationQueryOutcome
{
    SpecificationQueryOutcome()
    {
    }

    /// <summary>
    /// Expects the read model values in <see cref="SpecificationQueryModel.Result"/>.
    /// </summary>
    public sealed record Result : SpecificationQueryOutcome;

    /// <summary>
    /// Expects query validation to reject the call.
    /// </summary>
    /// <param name="Message">The first validation message, or <see langword="null"/> when no message is asserted.</param>
    public sealed record Error(string? Message = null) : SpecificationQueryOutcome;

    /// <summary>
    /// Expects the query to succeed with no instance or no rows.
    /// </summary>
    public sealed record NoResult : SpecificationQueryOutcome;
}
